using NAudio.CoreAudioApi;
using NAudio.Wave;
using OpenDive.Core.Voice;
using OpenDive.Voice.Audio;

namespace OpenDive.Voice.Capture;

/// <summary>
/// WASAPI microphone capture converted to 16 kHz mono float frames. Frames and
/// levels are raised on the capture thread; consumers marshal to their UI.
/// </summary>
public sealed class WasapiAudioCapture : IAudioCapture
{
    public const int TargetSampleRate = 16000;

    private readonly WasapiCapture _capture;
    private readonly AudioSampleFormat _format;
    private readonly StreamingResampler _resampler = new();
    private bool _capturing;
    private bool _disposed;

    private WasapiAudioCapture(WasapiCapture capture)
    {
        _capture = capture;
        _format = FromWaveFormat(capture.WaveFormat);
        _capture.DataAvailable += OnDataAvailable;
    }

    public static WasapiAudioCapture Create()
    {
        if (!TryCreate(out var capture, out var error))
        {
            throw new InvalidOperationException(error);
        }

        return capture!;
    }

    public static bool TryCreate(out WasapiAudioCapture? capture, out string? error)
    {
        capture = null;
        error = null;
        try
        {
            capture = new WasapiAudioCapture(new WasapiCapture());
            return true;
        }
        catch (Exception exception)
        {
            error = $"Kein Mikrofon verfügbar: {exception.Message}";
            return false;
        }
    }

    public bool IsCapturing => _capturing;

    public VoiceAudioFormat OutputFormat { get; } = VoiceAudioFormat.ModelInput;

    public event EventHandler<ReadOnlyMemory<float>>? FrameAvailable;

    public event EventHandler<AudioLevel>? LevelChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_capturing)
        {
            return Task.CompletedTask;
        }

        _resampler.Reset();
        _capture.StartRecording();
        _capturing = true;
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        if (_capturing)
        {
            _capturing = false;
            _capture.StopRecording();
        }

        return Task.CompletedTask;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs args)
    {
        if (!_capturing || args.BytesRecorded == 0)
        {
            return;
        }

        var mono = PcmDecoder.DecodeToMono(
            new ReadOnlySpan<byte>(args.Buffer, 0, args.BytesRecorded),
            _format);
        var resampled = _resampler.Process(mono, _format.SampleRate, TargetSampleRate);
        if (resampled.Length == 0)
        {
            return;
        }

        LevelChanged?.Invoke(this, AudioLevelMeter.Measure(resampled));
        FrameAvailable?.Invoke(this, resampled);
    }

    private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00AA00389B71");

    private static AudioSampleFormat FromWaveFormat(WaveFormat format)
    {
        var isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat
            || (format is WaveFormatExtensible extensible
                && extensible.SubFormat == IeeeFloatSubFormat);
        return new AudioSampleFormat(
            format.SampleRate,
            format.Channels,
            format.BitsPerSample,
            isFloat);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _capture.DataAvailable -= OnDataAvailable;
        if (_capturing)
        {
            _capturing = false;
            _capture.StopRecording();
        }

        _capture.Dispose();
    }
}
