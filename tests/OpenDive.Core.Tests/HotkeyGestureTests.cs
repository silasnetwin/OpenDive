using OpenDive.Core.Hotkeys;

namespace OpenDive.Core.Tests;

public sealed class HotkeyGestureTests
{
    [Theory]
    [InlineData("Ctrl+Shift+Space", "Ctrl+Shift+Space")]
    [InlineData("ctrl+alt+d", "Ctrl+Alt+D")]
    [InlineData("shift+ctrl+esc", "Ctrl+Shift+Escape")]
    [InlineData("Alt+F12", "Alt+F12")]
    [InlineData("Win+Ctrl+a", "Ctrl+Win+A")]
    [InlineData("Control+Alt+Delete", "Ctrl+Alt+Delete")]
    public void TryParse_NormalizesAndRoundtrips(string input, string expected)
    {
        var parsed = HotkeyGesture.TryParse(input, out var gesture);

        Assert.True(parsed);
        Assert.NotNull(gesture);
        Assert.Equal(expected, gesture.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+Ctrl+A")]
    [InlineData("Hyper+A")]
    [InlineData("Ctrl+A+B")]
    public void TryParse_RejectsInvalidGestures(string? input)
    {
        var parsed = HotkeyGesture.TryParse(input, out var gesture);

        Assert.False(parsed);
        Assert.Null(gesture);
    }
}
