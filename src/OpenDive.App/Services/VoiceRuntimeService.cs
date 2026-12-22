using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Automation;
using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;
using OpenDive.Voice.Audio;
using OpenDive.Voice.Capture;
using OpenDive.Voice.Interaction;
using OpenDive.Voice.Transcription;
using OpenDive.Voice.Vad;

namespace OpenDive.App.Services;

public sealed record VoiceStatus(VoiceState State, string Message, bool IsListening);

/// <summary>
/// App-side voice pipeline: WASAPI capture → VAD segmentation → local transcription
/// → intent routing into the pill or the running agent. Also owns optional SAPI TTS,
/// echo suppression and the barge-in controller.
/// </summary>
public sealed class VoiceRuntimeService : IDisposable
{
    private const int WaveformBands = 18;
    private readonly AgentRuntimeService _agent;
    private readonly BargeInController _bargeIn;
    private readonly ISpeechSynthesizer _synthesizer;
    private readonly AppPaths _paths;
    private readonly ILogger<VoiceRuntimeService> _logger;
    private readonly Dispatcher? _dispatcher;
    private readonly EchoGuard _echoGuard = new();
    private readonly IntentBuffer _intent = new();
    private readonly SpectrumAnalyzer _spectrum = new(WaveformBands);
    private readonly List<float> _window = [];
    private readonly SemaphoreSlim _transcriptionGate = new(1, 1);
    private AppSettings _settings = new();
    private WasapiAudioCapture? _capture;
    private IVoiceActivityDetector? _detector;
    private VadSegmenter? _segmenter;
    private ISpeechTranscriber? _transcriber;
    private CancellationTokenSource? _listen;
    private DateTimeOffset _lastLevelsAt = DateTimeOffset.MinValue;
    private bool _disposed;

    public VoiceRuntimeService(
        AgentRuntimeService agent,
        IExecutionControl executionControl,
        ISpeechSynthesizer synthesizer,
        BargeInController bargeIn,
        AppPaths paths,
        ILogger<VoiceRuntimeService> logger)
    {
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        _bargeIn = bargeIn ?? throw new ArgumentNullException(nameof(bargeIn));
        _synthesizer = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatcher = System.Windows.Application.Current?.Dispatcher;
        _agent.StatusChanged += OnAgentStatusChanged;
    }

    public event EventHandler<VoiceStatus>? StatusChanged;

    public event EventHandler<IReadOnlyList<float>>? LevelsChanged;

    /// <summary>Final text destined for the pill input (no agent run active).</summary>
    public event EventHandler<string>? TranscriptReady;

    /// <summary>Text sent to a running agent as a barge-in instruction.</summary>
    public event EventHandler<string>? BargeInInstructionSent;

    public bool IsListening { get; private set; }

    public string? LastError { get; private set; }

    public void UpdateSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public async Task<bool> StartListeningAsync()
    {
        if (IsListening)
        {
            return true;
        }

        var voice = _settings.Voice;
        if (!voice.EnableVoiceInput)
        {
            Publish(VoiceState.Error, "Spracheingabe ist in den Einstellungen deaktiviert.");
            return false;
        }

        if (!WasapiAudioCapture.TryCreate(out var capture, out var error) || capture is null)
        {
            LastError = error;
            Publish(VoiceState.Error, error ?? "Kein Mikrofon verfügbar.");
            return false;
        }

        ISpeechTranscriber? transcriber = null;
        IVoiceActivityDetector? detector = null;
        try
        {
            transcriber = TranscriberFactory.Create(voice, _paths);
            if (!transcriber.IsAvailable)
            {
                LastError = transcriber.UnavailableReason;
                Publish(VoiceState.Error, transcriber.UnavailableReason ?? "Transkription nicht verfügbar.");
                await transcriber.DisposeAsync();
                capture.Dispose();
                return false;
            }

            detector = VoiceActivityDetectorFactory.Create(
                TranscriberFactory.Resolve(_paths.ModelsDirectory, voice.SileroVadModel));
            _transcriber = transcriber;
            _detector = detector;
            _capture = capture;
            _segmenter = new VadSegmenter(detector);
            _segmenter.SpeechStarted += OnSpeechStarted;
            _segmenter.UtteranceCompleted += OnUtteranceCompleted;
            _window.Clear();
            _listen = new CancellationTokenSource();
            capture.FrameAvailable += OnFrameAvailable;
            await capture.StartAsync(_listen.Token);
            IsListening = true;
            LastError = null;
            Publish(VoiceState.Listening, "Hört zu …");
            _logger.LogInformation("Voice capture started with {Detector} and {Transcriber}.", detector.Name, transcriber.Name);
            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Voice capture could not start.");
            LastError = exception.Message;
            Publish(VoiceState.Error, exception.Message);
            capture.Dispose();
            detector?.Dispose();
            if (transcriber is not null)
            {
                await transcriber.DisposeAsync();
            }

            _capture = null;
            _detector = null;
            _transcriber = null;
            _segmenter = null;
            return false;
        }
    }

    public async Task StopListeningAsync()
    {
        if (!IsListening && _capture is null)
        {
            return;
        }

        IsListening = false;
        _listen?.Cancel();
        if (_capture is not null)
        {
            _capture.FrameAvailable -= OnFrameAvailable;
            await _capture.StopAsync();
            _capture.Dispose();
            _capture = null;
        }

        if (_segmenter is not null)
        {
            _segmenter.SpeechStarted -= OnSpeechStarted;
            _segmenter.UtteranceCompleted -= OnUtteranceCompleted;
            _segmenter = null;
        }

        _detector?.Dispose();
        _detector = null;
        _listen?.Dispose();
        _listen = null;
        _bargeIn.Abandon();
        Publish(VoiceState.Idle, "Spracheingabe aus.");
    }

    public async Task ToggleListeningAsync()
    {
        if (IsListening)
        {
            await StopListeningAsync();
        }
        else
        {
            await StartListeningAsync();
        }
    }

    public async Task SpeakAsync(string text)
    {
        if (!_settings.Voice.EnableTextToSpeech || !_synthesizer.IsAvailable || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        _echoGuard.OnSpeechStarted(text, null, now);
        Publish(VoiceState.Speaking, "Spricht …");
        try
        {
            await _synthesizer.SpeakAsync(text);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user or by a barge-in.
        }
        finally
        {
            _echoGuard.OnSpeechFinished(DateTimeOffset.UtcNow);
            Publish(
                IsListening ? VoiceState.Listening : VoiceState.Idle,
                IsListening ? "Hört zu …" : "Bereit");
        }
    }

    public void StopSpeaking() => _synthesizer.Stop();

    private void OnFrameAvailable(object? sender, ReadOnlyMemory<float> samples)
    {
        var span = samples.Span;
        var now = DateTimeOffset.UtcNow;
        if ((now - _lastLevelsAt) >= TimeSpan.FromMilliseconds(45))
        {
            _lastLevelsAt = now;
            var levels = _spectrum.Process(span).ToArray();
            Post(() => LevelsChanged?.Invoke(this, levels));
        }

        _window.AddRange(span.ToArray());
        var segmenter = _segmenter;
        if (segmenter is null)
        {
            return;
        }

        var windowSize = segmenter.WindowSize;
        var offset = 0;
        while (_window.Count - offset >= windowSize)
        {
            segmenter.Process(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_window)[offset..(offset + windowSize)]);
            offset += windowSize;
        }

        if (offset > 0)
        {
            _window.RemoveRange(0, offset);
        }
    }

    private void OnSpeechStarted(object? sender, EventArgs args)
    {
        Publish(VoiceState.SpeechDetected, "Sprache erkannt …");
        if (!_agent.IsRunning)
        {
            return;
        }

        _bargeIn.AgentIsActive = true;
        if (_bargeIn.OnSpeechStarted(DateTimeOffset.UtcNow))
        {
            Publish(VoiceState.BargeIn, "Barge-in: Agent pausiert.");
        }
    }

    private void OnUtteranceCompleted(object? sender, VoiceUtterance utterance) =>
        _ = TranscribeAsync(utterance);

    private async Task TranscribeAsync(VoiceUtterance utterance)
    {
        var transcriber = _transcriber;
        if (transcriber is null)
        {
            return;
        }

        await _transcriptionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            Publish(VoiceState.Transcribing, "Transkribiert …");
            var token = _listen?.Token ?? CancellationToken.None;
            var result = await transcriber.TranscribeAsync(utterance.Samples, token).ConfigureAwait(false);
            if (!result.HasText)
            {
                Publish(VoiceState.Listening, "Nichts verstanden.");
                ResumeAfterEcho();
                return;
            }

            if (_echoGuard.Suppresses(result.Text, DateTimeOffset.UtcNow))
            {
                _logger.LogDebug("Discarded transcript as TTS echo.");
                Publish(VoiceState.Listening, "Echo verworfen.");
                ResumeAfterEcho();
                return;
            }

            _intent.Append(result.Text);
            if (_agent.IsRunning)
            {
                _agent.SendUserInstruction(result.Text);
                _bargeIn.Resume();
                Post(() => BargeInInstructionSent?.Invoke(this, result.Text));
                Publish(VoiceState.Listening, "Barge-in gesendet.");
            }
            else
            {
                var text = _intent.FullIntent;
                Post(() => TranscriptReady?.Invoke(this, text));
                Publish(VoiceState.Listening, "Transkript bereit.");
            }
        }
        catch (OperationCanceledException)
        {
            // Listening stopped while transcribing.
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Transcription failed.");
            Publish(VoiceState.Error, $"Transkription fehlgeschlagen: {exception.Message}");
        }
        finally
        {
            _transcriptionGate.Release();
        }
    }

    private void ResumeAfterEcho()
    {
        if (_bargeIn.IsBargedIn)
        {
            _bargeIn.Resume();
        }
    }

    private void OnAgentStatusChanged(object? sender, AgentRuntimeStatus status)
    {
        if (!status.IsRunning)
        {
            _bargeIn.AgentIsActive = false;
            _bargeIn.Abandon();
        }

        if (status.State is Core.Agent.AgentState.NeedsUser or Core.Agent.AgentState.Completed)
        {
            _ = SpeakAsync(status.Message);
        }
    }

    private void Publish(VoiceState state, string message) =>
        Post(() => StatusChanged?.Invoke(this, new VoiceStatus(state, message, IsListening)));

    private void Post(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _agent.StatusChanged -= OnAgentStatusChanged;
        StopListeningAsync().GetAwaiter().GetResult();
        _transcriber?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _transcriber = null;
        _transcriptionGate.Dispose();
    }
}
