using OpenDive.Core.Agent;

namespace OpenDive.Agent.FastPath;

public sealed class FastCommandParser
{
    private static readonly string[] LaunchPrefixes =
    [
        "öffne ",
        "oeffne ",
        "starte ",
        "open ",
        "launch ",
        "start ",
    ];

    private static readonly Dictionary<string, string> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enter"] = "Enter",
        ["return"] = "Enter",
        ["esc"] = "Escape",
        ["escape"] = "Escape",
        ["space"] = "Space",
        ["leertaste"] = "Space",
        ["tab"] = "Tab",
        ["backspace"] = "Backspace",
        ["delete"] = "Delete",
        ["entf"] = "Delete",
        ["up"] = "Up",
        ["hoch"] = "Up",
        ["down"] = "Down",
        ["runter"] = "Down",
        ["left"] = "Left",
        ["links"] = "Left",
        ["right"] = "Right",
        ["rechts"] = "Right",
        ["pageup"] = "PageUp",
        ["pagedown"] = "PageDown",
        ["home"] = "Home",
        ["end"] = "End",
    };

    public bool TryParse(string? input, out FastCommand? command)
    {
        command = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var text = string.Join(' ', input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var lower = text.ToLowerInvariant();

        foreach (var prefix in LaunchPrefixes)
        {
            if (lower.StartsWith(prefix, StringComparison.Ordinal) && text.Length > prefix.Length)
            {
                command = new FastCommand(FastCommandKind.LaunchApp, text, AppName: text[prefix.Length..].Trim());
                return true;
            }
        }

        if (lower is "scrolle runter" or "runter scrollen" or "scroll down" or "nach unten scrollen")
        {
            command = new FastCommand(FastCommandKind.Scroll, text, ScrollDelta: -120);
            return true;
        }

        if (lower is "scrolle hoch" or "hoch scrollen" or "scroll up" or "nach oben scrollen")
        {
            command = new FastCommand(FastCommandKind.Scroll, text, ScrollDelta: 120);
            return true;
        }

        foreach (var prefix in new[] { "drücke ", "drucke ", "press ", "tippe " })
        {
            if (lower.StartsWith(prefix, StringComparison.Ordinal) && text.Length > prefix.Length)
            {
                command = new FastCommand(
                    FastCommandKind.PressKey,
                    text,
                    Key: NormalizeKey(text[prefix.Length..].Trim()));
                return true;
            }
        }

        if (lower.Contains("minimier", StringComparison.Ordinal))
        {
            command = new FastCommand(FastCommandKind.WindowAction, text, WindowAction: "Minimize");
            return true;
        }

        if (lower.Contains("maximier", StringComparison.Ordinal))
        {
            command = new FastCommand(FastCommandKind.WindowAction, text, WindowAction: "Maximize");
            return true;
        }

        if (lower is "nächster tab" or "naechster tab" or "next tab")
        {
            command = new FastCommand(FastCommandKind.PressKey, text, Key: "Ctrl+Tab");
            return true;
        }

        if (lower is "vorheriger tab" or "previous tab" or "prev tab")
        {
            command = new FastCommand(FastCommandKind.PressKey, text, Key: "Ctrl+Shift+Tab");
            return true;
        }

        return false;
    }

    private static string NormalizeKey(string key) => KeyAliases.GetValueOrDefault(key, key);
}
