using OpenDive.Core.Voice;
using SherpaOnnx;

namespace OpenDive.Voice.Vad;

/// <summary>
/// Silero VAD through the sherpa-onnx runtime. The model file is optional; when it
/// is missing or the native runtime cannot start, <see cref="IsAvailable"/> is false
/// and the factory falls back to the energy detector.
/// </summary>
public sealed class SherpaSileroVoiceActivityDetector : IVoiceActivityDetector
{
    public const int WindowSamples = 512;

    private readonly VoiceActivityDetector? _detector;
    private readonly string _reason;
    private readonly float[] _padded = new float[WindowSamples];

    public SherpaSileroVoiceActivityDetector(string modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
        {
            _reason = $"Silero-VAD-Modell nicht gefunden: {modelPath}";
            return;
        }

        try
        {
            var config = new VadModelConfig
            {
                SampleRate = 16000,
                NumThreads = 1,
                Provider = "cpu",
                SileroVad = new SileroVadModelConfig
                {
                    Model = modelPath,
                    Threshold = 0.5f,
                    MinSilenceDuration = 0.55f,
                    MinSpeechDuration = 0.12f,
                    WindowSize = WindowSamples,
                    MaxSpeechDuration = 30f,
                },
            };
            _detector = new VoiceActivityDetector(config, bufferSizeInSeconds: 30f);
            IsAvailable = true;
            _reason = string.Empty;
        }
        catch (Exception exception)
        {
            _reason = exception.Message;
            IsAvailable = false;
        }
    }

    public string Name => "Silero VAD (sherpa-onnx)";

    public bool IsAvailable { get; }

    public string UnavailableReason => _reason;

    public int WindowSize => WindowSamples;

    public VadDecision Process(ReadOnlySpan<float> window)
    {
        if (_detector is null)
        {
            return VadDecision.Silence;
        }

        if (window.Length == WindowSamples)
        {
            _detector.AcceptWaveform(window.ToArray());
        }
        else
        {
            window[..Math.Min(window.Length, WindowSamples)].CopyTo(_padded);
            _detector.AcceptWaveform(_padded);
        }

        var isSpeech = _detector.IsSpeechDetected();
        // Only the boolean is consumed here; dropping segments keeps memory bounded.
        while (!_detector.IsEmpty())
        {
            _detector.Pop();
        }

        return new VadDecision(isSpeech, isSpeech ? 1f : 0f);
    }

    public void Dispose() => _detector?.Dispose();
}

public static class VoiceActivityDetectorFactory
{
    /// <summary>Prefers Silero when its model is usable, otherwise energy VAD.</summary>
    public static IVoiceActivityDetector Create(string? sileroModelPath)
    {
        if (!string.IsNullOrWhiteSpace(sileroModelPath))
        {
            var silero = new SherpaSileroVoiceActivityDetector(sileroModelPath);
            if (silero.IsAvailable)
            {
                return silero;
            }

            silero.Dispose();
        }

        return new EnergyVoiceActivityDetector();
    }
}
