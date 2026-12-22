namespace OpenDive.Automation.Input;

public static class VirtualKeyMap
{
    private static readonly Dictionary<string, ushort> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Backspace"] = 0x08,
        ["Tab"] = 0x09,
        ["Enter"] = 0x0D,
        ["Return"] = 0x0D,
        ["Shift"] = 0x10,
        ["Ctrl"] = 0x11,
        ["Control"] = 0x11,
        ["Alt"] = 0x12,
        ["Pause"] = 0x13,
        ["CapsLock"] = 0x14,
        ["Esc"] = 0x1B,
        ["Escape"] = 0x1B,
        ["Space"] = 0x20,
        ["PageUp"] = 0x21,
        ["PgUp"] = 0x21,
        ["PageDown"] = 0x22,
        ["PgDn"] = 0x22,
        ["End"] = 0x23,
        ["Home"] = 0x24,
        ["Left"] = 0x25,
        ["ArrowLeft"] = 0x25,
        ["Up"] = 0x26,
        ["ArrowUp"] = 0x26,
        ["Right"] = 0x27,
        ["ArrowRight"] = 0x27,
        ["Down"] = 0x28,
        ["ArrowDown"] = 0x28,
        ["PrintScreen"] = 0x2C,
        ["Insert"] = 0x2D,
        ["Ins"] = 0x2D,
        ["Delete"] = 0x2E,
        ["Del"] = 0x2E,
        ["Win"] = 0x5B,
        ["Windows"] = 0x5B,
        ["Apps"] = 0x5D,
        ["Menu"] = 0x5D,
        ["NumLock"] = 0x90,
        ["ScrollLock"] = 0x91,
        ["VolumeMute"] = 0xAD,
        ["VolumeDown"] = 0xAE,
        ["VolumeUp"] = 0xAF,
        ["MediaNextTrack"] = 0xB0,
        ["MediaPrevTrack"] = 0xB1,
        ["MediaPlayPause"] = 0xB3,
        ["BrowserBack"] = 0xA6,
        ["BrowserForward"] = 0xA7,
        ["BrowserRefresh"] = 0xA8,
    };

    public static bool TryParse(string? key, out ushort virtualKey, out bool extended)
    {
        virtualKey = 0;
        extended = false;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var trimmed = key.Trim();
        if (NamedKeys.TryGetValue(trimmed, out virtualKey))
        {
            extended = IsExtendedKey(trimmed);
            return true;
        }

        if (trimmed.Length == 1 && char.IsAsciiLetterOrDigit(trimmed[0]))
        {
            virtualKey = (ushort)char.ToUpperInvariant(trimmed[0]);
            return true;
        }

        if (trimmed.Length is 2 or 3
            && (trimmed[0] is 'F' or 'f')
            && int.TryParse(trimmed[1..], out var functionNumber)
            && functionNumber is >= 1 and <= 24)
        {
            virtualKey = (ushort)(0x70 + functionNumber - 1);
            return true;
        }

        return false;
    }

    public static bool IsModifierName(string key) =>
        key.Trim().Equals("Ctrl", StringComparison.OrdinalIgnoreCase)
        || key.Trim().Equals("Control", StringComparison.OrdinalIgnoreCase)
        || key.Trim().Equals("Alt", StringComparison.OrdinalIgnoreCase)
        || key.Trim().Equals("Shift", StringComparison.OrdinalIgnoreCase)
        || key.Trim().Equals("Win", StringComparison.OrdinalIgnoreCase)
        || key.Trim().Equals("Windows", StringComparison.OrdinalIgnoreCase);

    private static bool IsExtendedKey(string key) =>
        key is "Left" or "Up" or "Right" or "Down"
            or "ArrowLeft" or "ArrowUp" or "ArrowRight" or "ArrowDown"
            or "Insert" or "Ins" or "Delete" or "Del"
            or "Home" or "End" or "PageUp" or "PgUp" or "PageDown" or "PgDn"
            or "PrintScreen" or "NumLock"
            or "VolumeMute" or "VolumeDown" or "VolumeUp"
            or "MediaNextTrack" or "MediaPrevTrack" or "MediaPlayPause"
            or "BrowserBack" or "BrowserForward" or "BrowserRefresh";
}

public readonly record struct KeyChord(
    ushort VirtualKey,
    bool Extended,
    IReadOnlyList<ushort> ModifierVirtualKeys)
{
    public static bool TryParse(string? text, out KeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts.Any(string.IsNullOrEmpty))
        {
            return false;
        }

        var modifiers = new List<ushort>();
        for (var index = 0; index < parts.Length - 1; index++)
        {
            var modifier = parts[index].ToLowerInvariant() switch
            {
                "ctrl" or "control" => (ushort)0x11,
                "alt" => (ushort)0x12,
                "shift" => (ushort)0x10,
                "win" or "windows" => (ushort)0x5B,
                _ => (ushort)0,
            };

            if (modifier == 0 || modifiers.Contains(modifier))
            {
                return false;
            }

            modifiers.Add(modifier);
        }

        if (VirtualKeyMap.IsModifierName(parts[^1])
            || !VirtualKeyMap.TryParse(parts[^1], out var virtualKey, out var extended))
        {
            return false;
        }

        chord = new KeyChord(virtualKey, extended, modifiers);
        return true;
    }
}
