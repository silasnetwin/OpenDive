using OpenDive.Automation.Input;

namespace OpenDive.Automation.Tests;

public sealed class VirtualKeyMapTests
{
    [Theory]
    [InlineData("A", 0x41, false)]
    [InlineData("enter", 0x0D, false)]
    [InlineData("F12", 0x7B, false)]
    [InlineData("Up", 0x26, true)]
    [InlineData("PageDown", 0x22, true)]
    public void TryParse_MapsKnownKeys(string input, int expectedVirtualKey, bool expectedExtended)
    {
        Assert.True(VirtualKeyMap.TryParse(input, out var virtualKey, out var extended));

        Assert.Equal(expectedVirtualKey, virtualKey);
        Assert.Equal(expectedExtended, extended);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hyper")]
    [InlineData("F25")]
    public void TryParse_RejectsUnknownKeys(string? input) =>
        Assert.False(VirtualKeyMap.TryParse(input, out _, out _));

    [Fact]
    public void KeyChord_ParsesModifiersAndKey()
    {
        Assert.True(KeyChord.TryParse("Ctrl+Shift+S", out var chord));

        Assert.Equal(0x53, chord.VirtualKey);
        Assert.Equal([0x11, 0x10], chord.ModifierVirtualKeys);
    }

    [Theory]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Ctrl+S")]
    [InlineData("Hyper+S")]
    [InlineData("Ctrl+Shift")]
    public void KeyChord_RejectsInvalidInput(string input) =>
        Assert.False(KeyChord.TryParse(input, out _));
}
