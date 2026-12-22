using System.Speech.Synthesis;
using OpenDive.Core.Voice;

namespace OpenDive.Voice.Tts;

/// <summary>
/// Optional local speech output through Windows SAPI (System.Speech). Cancellation
/// stops the voice immediately, which the barge-in controller relies on.
/// </summary>
public sealed class WindowsSapiSpeechSynthesizer : ISpeechSynthesizer
{
    private readonly object _gate = new();
    private readonly SpeechSynthesizer? _synthesizer;
    private TaskCompletionSource? _completion;
    private bool _disposed;

    public WindowsSapiSpeechSynthesizer()
    {
        try
        {
            _synthesizer = new SpeechSynthesizer();
            _synthesizer.SetOutputToDefaultAudioDevice();
            _synthesizer.SpeakStarted += (_, _) => Started?.Invoke(this, EventArgs.Empty);
            _synthesizer.SpeakCompleted += OnSpeakCompleted;
            IsAvailable = true;
        }
        catch (Exception)
        {
            IsAvailable = false;
        }
    }

    public bool IsAvailable { get; }

    public bool IsSpeaking
    {
        get
        {
            lock (_gate)
            {
                return _synthesizer?.State == SynthesizerState.Speaking;
            }
        }
    }

    public event EventHandler? Started;

    public event EventHandler? Finished;

    public async Task SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(text) || _synthesizer is null)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Task completion;
        lock (_gate)
        {
            _synthesizer.SpeakAsyncCancelAll();
            _completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            completion = _completion.Task;
            _synthesizer.SpeakAsync(text);
        }

        using var registration = cancellationToken.Register(Stop);
        await completion.ConfigureAwait(false);
    }

    public void Stop()
    {
        if (_disposed)
        {
            return;
        }

        lock (_gate)
        {
            _synthesizer?.SpeakAsyncCancelAll();
            _completion?.TrySetResult();
            _completion = null;
        }
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs args)
    {
        lock (_gate)
        {
            _completion?.TrySetResult();
            _completion = null;
        }

        Finished?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        _synthesizer?.Dispose();
    }
}
