using OpenDive.Core.Voice;
using OpenDive.Voice.Vad;

namespace OpenDive.Voice.Tests;

public sealed class VadTests
{
    [Fact]
    public void EnergyVad_DetectsLoudSpeechAndRejectsSilence()
    {
        var detector = new EnergyVoiceActivityDetector();
        var silence = new float[320];
        var speech = Enumerable.Range(0, 320)
            .Select(index => 0.3f * MathF.Sin(2 * MathF.PI * 300 * index / 16000))
            .ToArray();

        for (var window = 0; window < 10; window++)
        {
            Assert.False(detector.Process(silence).IsSpeech);
        }

        var decision = detector.Process(speech);

        Assert.True(decision.IsSpeech);
        Assert.True(decision.Probability > 0);
        detector.Dispose();
    }

    [Fact]
    public void EnergyVad_QuietNoise_StaysBelowThreshold()
    {
        var detector = new EnergyVoiceActivityDetector();
        var noise = Enumerable.Range(0, 320).Select(index => 0.0005f * (index % 3)).ToArray();

        Assert.False(detector.Process(noise).IsSpeech);
    }

    [Fact]
    public void VadSegmenter_ShortBlip_ProducesNoUtterance()
    {
        var detector = new PatternDetector { IsSpeech = true };
        var segmenter = new VadSegmenter(
            detector,
            minimumSpeech: TimeSpan.FromMilliseconds(140),
            hangover: TimeSpan.FromMilliseconds(100));
        var utterances = new List<VoiceUtterance>();
        segmenter.UtteranceCompleted += (_, utterance) => utterances.Add(utterance);

        for (var window = 0; window < 4; window++)
        {
            segmenter.Process(Window());
        }

        detector.IsSpeech = false;
        for (var window = 0; window < 10; window++)
        {
            segmenter.Process(Window());
        }

        Assert.Empty(utterances);
    }

    [Fact]
    public void VadSegmenter_SpeechThenSilence_CompletesUtterance()
    {
        var detector = new PatternDetector { IsSpeech = true };
        var segmenter = new VadSegmenter(
            detector,
            minimumSpeech: TimeSpan.FromMilliseconds(100),
            hangover: TimeSpan.FromMilliseconds(200),
            preRoll: TimeSpan.FromMilliseconds(100),
            minimumUtterance: TimeSpan.FromMilliseconds(50));
        var started = 0;
        var utterances = new List<VoiceUtterance>();
        segmenter.SpeechStarted += (_, _) => started++;
        segmenter.UtteranceCompleted += (_, utterance) => utterances.Add(utterance);

        for (var window = 0; window < 8; window++)
        {
            segmenter.Process(Window());
        }

        detector.IsSpeech = false;
        for (var window = 0; window < 12; window++)
        {
            segmenter.Process(Window());
        }

        Assert.Equal(1, started);
        var utterance = Assert.Single(utterances);
        Assert.False(utterance.WasForced);
        Assert.True(utterance.Duration > TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public void VadSegmenter_MaximumLength_ForcesUtterance()
    {
        var detector = new PatternDetector { IsSpeech = true };
        var segmenter = new VadSegmenter(
            detector,
            minimumSpeech: TimeSpan.FromMilliseconds(20),
            hangover: TimeSpan.FromSeconds(10),
            preRoll: TimeSpan.FromMilliseconds(20),
            maximumUtterance: TimeSpan.FromMilliseconds(100),
            minimumUtterance: TimeSpan.FromMilliseconds(20));
        var utterances = new List<VoiceUtterance>();
        segmenter.UtteranceCompleted += (_, utterance) => utterances.Add(utterance);

        for (var window = 0; window < 20 && utterances.Count == 0; window++)
        {
            segmenter.Process(Window());
        }

        var utterance = Assert.Single(utterances);
        Assert.True(utterance.WasForced);
    }

    [Fact]
    public void VadSegmenter_Flush_EmitsCurrentUtterance()
    {
        var detector = new PatternDetector { IsSpeech = true };
        var segmenter = new VadSegmenter(
            detector,
            minimumSpeech: TimeSpan.FromMilliseconds(20),
            minimumUtterance: TimeSpan.FromMilliseconds(20));
        var utterances = new List<VoiceUtterance>();
        segmenter.UtteranceCompleted += (_, utterance) => utterances.Add(utterance);
        for (var window = 0; window < 5; window++)
        {
            segmenter.Process(Window());
        }

        segmenter.Flush();

        Assert.Single(utterances);
    }

    private static float[] Window() => new float[320];

    private sealed class PatternDetector : IVoiceActivityDetector
    {
        public bool IsSpeech { get; set; }

        public string Name => "pattern";

        public bool IsAvailable => true;

        public int WindowSize => 320;

        public VadDecision Process(ReadOnlySpan<float> window) =>
            new(IsSpeech, IsSpeech ? 1f : 0f);

        public void Dispose()
        {
        }
    }
}
