using OpenDive.Core.Voice;

namespace OpenDive.Voice.Vad;

public sealed record VoiceUtterance(
    float[] Samples,
    TimeSpan Duration,
    DateTimeOffset CompletedAt,
    bool WasForced)
{
    public int SampleRate => VoiceAudioFormat.ModelInput.SampleRate;
}

/// <summary>
/// Turns per-window VAD decisions into complete utterances with pre-roll, speech
/// onset confirmation, hangover and a maximum length. Pure state machine over
/// fixed windows; it performs no audio I/O.
/// </summary>
public sealed class VadSegmenter
{
    private readonly IVoiceActivityDetector _detector;
    private readonly int _sampleRate;
    private readonly int _minimumSpeechSamples;
    private readonly int _hangoverSamples;
    private readonly int _preRollSamples;
    private readonly int _maximumUtteranceSamples;
    private readonly int _minimumUtteranceSamples;
    private readonly List<float> _rolling = [];
    private readonly List<float> _utterance = [];
    private int _consecutiveSpeech;
    private int _silence;
    private bool _inSpeech;

    public VadSegmenter(
        IVoiceActivityDetector detector,
        TimeSpan? minimumSpeech = null,
        TimeSpan? hangover = null,
        TimeSpan? preRoll = null,
        TimeSpan? maximumUtterance = null,
        TimeSpan? minimumUtterance = null)
    {
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _sampleRate = VoiceAudioFormat.ModelInput.SampleRate;
        _minimumSpeechSamples = Samples(minimumSpeech ?? TimeSpan.FromMilliseconds(140));
        _hangoverSamples = Samples(hangover ?? TimeSpan.FromMilliseconds(650));
        _preRollSamples = Samples(preRoll ?? TimeSpan.FromMilliseconds(300));
        _maximumUtteranceSamples = Samples(maximumUtterance ?? TimeSpan.FromSeconds(30));
        _minimumUtteranceSamples = Samples(minimumUtterance ?? TimeSpan.FromMilliseconds(250));
    }

    public event EventHandler? SpeechStarted;

    public event EventHandler<VoiceUtterance>? UtteranceCompleted;

    public bool IsSpeaking => _inSpeech;

    public float LastProbability { get; private set; }

    public int WindowSize => _detector.WindowSize;

    public void Process(ReadOnlySpan<float> window)
    {
        var decision = _detector.Process(window);
        LastProbability = decision.Probability;
        var rollingLimit = _preRollSamples + _minimumSpeechSamples;
        _rolling.AddRange(window.ToArray());
        if (_rolling.Count > rollingLimit)
        {
            _rolling.RemoveRange(0, _rolling.Count - rollingLimit);
        }

        if (!_inSpeech)
        {
            if (decision.IsSpeech)
            {
                _consecutiveSpeech += window.Length;
                if (_consecutiveSpeech >= _minimumSpeechSamples)
                {
                    _inSpeech = true;
                    _silence = 0;
                    _utterance.Clear();
                    _utterance.AddRange(_rolling);
                    _rolling.Clear();
                    SpeechStarted?.Invoke(this, EventArgs.Empty);
                }
            }
            else
            {
                _consecutiveSpeech = 0;
            }

            return;
        }

        _utterance.AddRange(window.ToArray());
        if (decision.IsSpeech)
        {
            _silence = 0;
        }
        else
        {
            _silence += window.Length;
        }

        if (_silence >= _hangoverSamples)
        {
            Finish(forced: false);
        }
        else if (_utterance.Count >= _maximumUtteranceSamples)
        {
            Finish(forced: true);
        }
    }

    /// <summary>Flushes the current utterance, e.g. when listening stops.</summary>
    public void Flush()
    {
        if (_inSpeech)
        {
            Finish(forced: true);
        }
    }

    public void Reset()
    {
        _rolling.Clear();
        _utterance.Clear();
        _consecutiveSpeech = 0;
        _silence = 0;
        _inSpeech = false;
        LastProbability = 0;
    }

    private void Finish(bool forced)
    {
        var samples = _utterance.ToArray();
        var duration = TimeSpan.FromSeconds((double)samples.Length / _sampleRate);
        _inSpeech = false;
        _consecutiveSpeech = 0;
        _silence = 0;
        _utterance.Clear();
        _rolling.Clear();
        if (samples.Length >= _minimumUtteranceSamples)
        {
            UtteranceCompleted?.Invoke(this, new VoiceUtterance(
                samples,
                duration,
                DateTimeOffset.UtcNow,
                forced));
        }
    }

    private int Samples(TimeSpan duration) =>
        Math.Max(1, (int)Math.Round(duration.TotalSeconds * _sampleRate));
}
