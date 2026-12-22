namespace OpenDive.Core.Voice;

/// <summary>
/// High-level state of the voice pipeline. The pill renders it; the barge-in
/// controller reacts to it.
/// </summary>
public enum VoiceState
{
    Idle,
    Listening,
    SpeechDetected,
    Transcribing,
    BargeIn,
    Speaking,
    Error,
}

public sealed record VoiceAudioFormat(int SampleRate, int Channels)
{
    public static VoiceAudioFormat ModelInput { get; } = new(16000, 1);
}

public readonly record struct AudioLevel(float Rms, float Peak)
{
    public static AudioLevel Silence { get; } = new(0, 0);

    /// <summary>Loudness in dBFS, clamped to a useful range.</summary>
    public float Decibels => Rms <= 0.000001f
        ? -120f
        : Math.Clamp(20f * MathF.Log10(Rms), -120f, 0f);
}

public sealed record VadDecision(
    bool IsSpeech,
    float Probability,
    bool IsSpeechStart = false,
    bool IsSpeechEnd = false)
{
    public static VadDecision Silence { get; } = new(false, 0f);
}

public sealed record TranscriptionSegment(TimeSpan Start, TimeSpan End, string Text);

public sealed record TranscriptionResult(
    string Text,
    string? Language,
    TimeSpan Duration,
    bool IsFinal,
    IReadOnlyList<TranscriptionSegment>? Segments = null)
{
    public static TranscriptionResult Empty { get; } =
        new(string.Empty, null, TimeSpan.Zero, IsFinal: true);

    public bool HasText => !string.IsNullOrWhiteSpace(Text);
}

/// <summary>Captures microphone audio and delivers 16 kHz mono float frames.</summary>
public interface IAudioCapture : IDisposable
{
    bool IsCapturing { get; }

    VoiceAudioFormat OutputFormat { get; }

    event EventHandler<ReadOnlyMemory<float>>? FrameAvailable;

    event EventHandler<AudioLevel>? LevelChanged;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();
}

/// <summary>
/// Voice activity detection over fixed windows of 16 kHz mono audio. Implementations
/// may be model-backed; the energy fallback is always available.
/// </summary>
public interface IVoiceActivityDetector : IDisposable
{
    string Name { get; }

    bool IsAvailable { get; }

    int WindowSize { get; }

    VadDecision Process(ReadOnlySpan<float> window);
}

/// <summary>Transcribes a complete utterance (16 kHz mono float samples).</summary>
public interface ISpeechTranscriber : IAsyncDisposable
{
    string Name { get; }

    bool IsAvailable { get; }

    string? UnavailableReason { get; }

    Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> samples,
        CancellationToken cancellationToken = default);
}

/// <summary>Optional local text-to-speech output.</summary>
public interface ISpeechSynthesizer : IDisposable
{
    bool IsAvailable { get; }

    bool IsSpeaking { get; }

    event EventHandler? Started;

    event EventHandler? Finished;

    Task SpeakAsync(string text, CancellationToken cancellationToken = default);

    void Stop();
}
