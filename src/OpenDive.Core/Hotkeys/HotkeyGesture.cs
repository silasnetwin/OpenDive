using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace OpenDive.Core.Hotkeys;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

/// <summary>
/// A platform-neutral hotkey description. The Windows layer maps it to RegisterHotKey.
/// </summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, string Key)
{
    private static readonly Dictionary<string, string> KnownKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["space"] = "Space",
        ["esc"] = "Escape",
        ["escape"] = "Escape",
        ["enter"] = "Enter",
        ["return"] = "Enter",
        ["tab"] = "Tab",
        ["backspace"] = "Backspace",
        ["delete"] = "Delete",
        ["del"] = "Delete",
        ["insert"] = "Insert",
        ["ins"] = "Insert",
        ["home"] = "Home",
        ["end"] = "End",
        ["pageup"] = "PageUp",
        ["pgup"] = "PageUp",
        ["pagedown"] = "PageDown",
        ["pgdn"] = "PageDown",
        ["up"] = "Up",
        ["arrowup"] = "Up",
        ["down"] = "Down",
        ["arrowdown"] = "Down",
        ["left"] = "Left",
        ["arrowleft"] = "Left",
        ["right"] = "Right",
        ["arrowright"] = "Right",
        ["printscreen"] = "PrintScreen",
        ["pause"] = "Pause",
    };

    public static bool TryParse([NotNullWhen(true)] string? text, [NotNullWhen(true)] out HotkeyGesture? gesture)
    {
        gesture = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts.Any(string.IsNullOrEmpty))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        for (var index = 0; index < parts.Length - 1; index++)
        {
            var modifier = parts[index].ToLowerInvariant() switch
            {
                "ctrl" or "control" => HotkeyModifiers.Control,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                "win" or "windows" => HotkeyModifiers.Windows,
                _ => HotkeyModifiers.None,
            };

            if (modifier == HotkeyModifiers.None || modifiers.HasFlag(modifier))
            {
                return false;
            }

            modifiers |= modifier;
        }

        var key = NormalizeKey(parts[^1]);
        if (string.IsNullOrWhiteSpace(key)
            || key.Contains('+', StringComparison.Ordinal)
            || IsModifierName(key))
        {
            return false;
        }

        gesture = new HotkeyGesture(modifiers, key);
        return true;
    }

    private static bool IsModifierName(string key) =>
        key.ToLowerInvariant() is "ctrl" or "control" or "alt" or "shift" or "win" or "windows";

    private static string NormalizeKey(string key)
    {
        key = key.Trim();
        if (key.Length == 1)
        {
            return key.ToUpperInvariant();
        }

        if (KnownKeys.TryGetValue(key, out var known))
        {
            return known;
        }

        if (key.Length is 2 or 3 && (key[0] is 'f' or 'F') && int.TryParse(key[1..], out var functionNumber)
            && functionNumber is >= 1 and <= 24)
        {
            return $"F{functionNumber}";
        }

        return key;
    }

    public override string ToString()
    {
        var builder = new StringBuilder();
        AppendModifier(builder, HotkeyModifiers.Control, "Ctrl");
        AppendModifier(builder, HotkeyModifiers.Alt, "Alt");
        AppendModifier(builder, HotkeyModifiers.Shift, "Shift");
        AppendModifier(builder, HotkeyModifiers.Windows, "Win");
        if (builder.Length > 0)
        {
            builder.Append('+');
        }

        builder.Append(Key);
        return builder.ToString();
    }

    private void AppendModifier(StringBuilder builder, HotkeyModifiers modifier, string label)
    {
        if (!Modifiers.HasFlag(modifier))
        {
            return;
        }

        if (builder.Length > 0)
        {
            builder.Append('+');
        }

        builder.Append(label);
    }
}
