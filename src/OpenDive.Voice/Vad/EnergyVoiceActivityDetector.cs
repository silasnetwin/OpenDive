using OpenDive.Core.Voice;
using OpenDive.Voice.Audio;

namespace OpenDive.Voice.Vad;

/// <summary>
/// Always-available fallback: adaptive noise floor plus an energy margin. It is
/// deliberately simple and never hides speech behind a missing model.
/// </summary>
public sealed class EnergyVoiceActivityDetector : IVoiceActivityDetector
{
    public const int DefaultWindowSize = 320;

    private readonly float _marginDb;
    private readonly float _minimumThresholdDb;
    private float _noiseFloorDb = -60f;
    private bool _initialized;

    public EnergyVoiceActivityDetector(float marginDb = 9f, float minimumThresholdDb = -52f)
    {
        _marginDb = marginDb;
        _minimumThresholdDb = minimumThresholdDb;
    }

    public string Name => "Energy VAD";

    public bool IsAvailable => true;

    public int WindowSize => DefaultWindowSize;

    public VadDecision Process(ReadOnlySpan<float> window)
    {
        var decibels = AudioLevelMeter.Measure(window).Decibels;
        if (!_initialized)
        {
            _noiseFloorDb = Math.Max(decibels, -80f);
            _initialized = true;
        }

        var threshold = Math.Max(_noiseFloorDb + _marginDb, _minimumThresholdDb);
        var isSpeech = decibels > threshold;
        if (isSpeech)
        {
            return new VadDecision(true, Math.Clamp((decibels - threshold) / 20f, 0.1f, 1f));
        }

        // The floor only adapts while quiet, so loud speech cannot push it up.
        _noiseFloorDb = (_noiseFloorDb * 0.97f) + (Math.Max(decibels, -90f) * 0.03f);
        return new VadDecision(false, 0f);
    }

    public void Dispose()
    {
    }
}
