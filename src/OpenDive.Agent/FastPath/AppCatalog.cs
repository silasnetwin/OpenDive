namespace OpenDive.Agent.FastPath;

public sealed record AppEntry(
    string Id,
    string DisplayName,
    IReadOnlyList<string> Aliases,
    string LaunchTarget);

public sealed record AppMatchResult(IReadOnlyList<AppEntry> Matches, bool IsAmbiguous)
{
    public AppEntry? Best => IsAmbiguous ? null : Matches.FirstOrDefault();
}

/// <summary>
/// Small, local app catalog with exact/prefix/contains/edit-distance matching.
/// Unknown or ambiguous names deliberately fall back to the model instead of
/// launching an arbitrary executable.
/// </summary>
public sealed class AppCatalog
{
    private readonly IReadOnlyList<AppEntry> _entries;

    public AppCatalog(IEnumerable<AppEntry>? entries = null)
    {
        _entries = (entries ?? DefaultEntries).ToArray();
    }

    public static IReadOnlyList<AppEntry> DefaultEntries { get; } =
    [
        new("firefox", "Firefox", ["firefox", "mozilla firefox", "mozilla"], "firefox.exe"),
        new("explorer", "Explorer", ["explorer", "dateien", "datei explorer", "files"], "explorer.exe"),
        new("calculator", "Rechner", ["rechner", "calculator", "calc"], "calc.exe"),
        new("notepad", "Editor", ["notepad", "editor", "texteditor"], "notepad.exe"),
        new("settings", "Einstellungen", ["einstellungen", "settings", "windows einstellungen"], "ms-settings:"),
        new("terminal", "Terminal", ["terminal", "konsole", "powershell", "cmd"], "wt.exe"),
        new("edge", "Edge", ["edge", "microsoft edge"], "msedge.exe"),
        new("chrome", "Chrome", ["chrome", "google chrome"], "chrome.exe"),
        new("discord", "Discord", ["discord"], "discord.exe"),
        new("spotify", "Spotify", ["spotify"], "spotify.exe"),
    ];

    public AppMatchResult Resolve(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new AppMatchResult([], IsAmbiguous: false);
        }

        var normalized = Normalize(query);
        var scored = _entries
            .Select(entry => (Entry: entry, Score: Score(normalized, entry)))
            .Where(candidate => candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (scored.Length == 0)
        {
            return new AppMatchResult([], IsAmbiguous: false);
        }

        var bestScore = scored[0].Score;
        var best = scored.Where(candidate => candidate.Score == bestScore).Select(candidate => candidate.Entry).ToArray();
        if (best.Length > 1)
        {
            return new AppMatchResult(best, IsAmbiguous: true);
        }

        var nearTie = scored
            .Skip(1)
            .Where(candidate => bestScore - candidate.Score < 8)
            .Select(candidate => candidate.Entry)
            .ToArray();
        if (nearTie.Length > 0)
        {
            return new AppMatchResult([best[0], .. nearTie], IsAmbiguous: true);
        }

        return new AppMatchResult(best, IsAmbiguous: false);
    }

    private static int Score(string query, AppEntry entry)
    {
        var names = new[] { entry.DisplayName, entry.Id }
            .Concat(entry.Aliases)
            .Select(Normalize)
            .ToArray();

        var best = 0;
        foreach (var name in names)
        {
            if (name == query)
            {
                best = Math.Max(best, 100);
            }
            else if (name.StartsWith(query, StringComparison.Ordinal))
            {
                best = Math.Max(best, 85);
            }
            else if (name.Contains(query, StringComparison.Ordinal))
            {
                best = Math.Max(best, 70);
            }
            else if (query.Length >= 3)
            {
                var distance = Levenshtein(query, name);
                if (distance <= 2)
                {
                    best = Math.Max(best, 60 - (distance * 10));
                }
            }
        }

        return best;
    }

    private static string Normalize(string value) =>
        string.Join(' ', value
            .Trim()
            .ToLowerInvariant()
            .Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries));

    private static int Levenshtein(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var column = 0; column <= right.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var cost = left[row - 1] == right[column - 1] ? 0 : 1;
                current[column] = Math.Min(
                    Math.Min(current[column - 1] + 1, previous[column] + 1),
                    previous[column - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
