using System.Text;

namespace OpenDive.Voice.Interaction;

/// <summary>
/// Accumulates partial and final transcripts into one intent. Partial updates replace
/// the current tail; repeated finals are ignored. The committed history survives
/// barge-ins so multi-step references stay intact.
/// </summary>
public sealed class IntentBuffer
{
    private readonly List<string> _committed = [];
    private string _current = string.Empty;

    public string Current => _current;

    public IReadOnlyList<string> Committed => _committed;

    public string FullIntent => _committed.Count == 0
        ? _current
        : string.Join(' ', _committed.Append(_current).Where(part => part.Length > 0));

    public bool Append(string? text)
    {
        var normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return false;
        }

        if (_current.Length == 0)
        {
            _current = normalized;
            return true;
        }

        if (normalized.StartsWith(_current, StringComparison.OrdinalIgnoreCase))
        {
            _current = normalized;
            return true;
        }

        if (_current.StartsWith(normalized, StringComparison.OrdinalIgnoreCase)
            || _current.EndsWith(normalized, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _current = $"{_current} {normalized}";
        return true;
    }

    public string Commit()
    {
        var committed = _current;
        _current = string.Empty;
        if (committed.Length > 0)
        {
            _committed.Add(committed);
        }

        return committed;
    }

    public void Clear()
    {
        _current = string.Empty;
        _committed.Clear();
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var lastWasSpace = false;
        foreach (var character in text.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(character);
            lastWasSpace = false;
        }

        return builder.ToString();
    }
}
