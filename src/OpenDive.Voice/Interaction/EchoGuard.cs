using System.Text;

namespace OpenDive.Voice.Interaction;

/// <summary>
/// Suppresses transcripts that are most likely the microphone hearing our own TTS.
/// No acoustic echo cancellation is attempted; the guard compares the recognized
/// text with what was just spoken and applies a short cooldown.
/// </summary>
public sealed class EchoGuard
{
    private readonly double _strongSimilarity;
    private readonly double _cooldownSimilarity;
    private readonly TimeSpan _cooldown;
    private string[] _spokenTokens = [];
    private DateTimeOffset _speechEndsAt = DateTimeOffset.MinValue;

    public EchoGuard(
        double strongSimilarity = 0.6,
        double cooldownSimilarity = 0.35,
        TimeSpan? cooldown = null)
    {
        _strongSimilarity = strongSimilarity;
        _cooldownSimilarity = cooldownSimilarity;
        _cooldown = cooldown ?? TimeSpan.FromMilliseconds(900);
    }

    public bool HasSpokenText => _spokenTokens.Length > 0;

    public void OnSpeechStarted(string text, TimeSpan? estimatedDuration, DateTimeOffset now)
    {
        _spokenTokens = Tokenize(text);
        _speechEndsAt = now + (estimatedDuration ?? EstimateDuration(_spokenTokens));
    }

    public void OnSpeechFinished(DateTimeOffset now) => _speechEndsAt = now;

    /// <summary>Returns true when the transcript should be discarded as echo.</summary>
    public bool Suppresses(string? transcript, DateTimeOffset now)
    {
        if (_spokenTokens.Length == 0)
        {
            return false;
        }

        var tokens = Tokenize(transcript);
        if (tokens.Length == 0)
        {
            return false;
        }

        var similarity = Similarity(tokens, _spokenTokens);
        if (similarity >= _strongSimilarity)
        {
            return true;
        }

        return now <= _speechEndsAt + _cooldown && similarity >= _cooldownSimilarity;
    }

    public void Reset()
    {
        _spokenTokens = [];
        _speechEndsAt = DateTimeOffset.MinValue;
    }

    /// <summary>Token overlap (Jaccard): shared tokens divided by all distinct tokens.</summary>
    public static double Similarity(IReadOnlyCollection<string> transcript, IReadOnlyCollection<string> spoken)
    {
        if (transcript.Count == 0 || spoken.Count == 0)
        {
            return 0;
        }

        var transcriptSet = transcript.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var spokenSet = spoken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var shared = transcriptSet.Count(spokenSet.Contains);
        var union = transcriptSet.Count + spokenSet.Count - shared;
        return union == 0 ? 0 : (double)shared / union;
    }

    public static string[] Tokenize(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : text
                .ToLowerInvariant()
                .Split(
                    [' ', '\t', '\r', '\n', '.', ',', '!', '?', ';', ':', '"', '\'', '(', ')', '[', ']'],
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static TimeSpan EstimateDuration(IReadOnlyCollection<string> tokens) =>
        TimeSpan.FromMilliseconds(250 + (tokens.Count * 320));
}
