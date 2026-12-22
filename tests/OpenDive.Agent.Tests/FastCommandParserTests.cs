using OpenDive.Agent.FastPath;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Tests;

public sealed class FastCommandParserTests
{
    private readonly FastCommandParser _parser = new();

    [Theory]
    [InlineData("Öffne Firefox", "Firefox")]
    [InlineData("starte explorer", "explorer")]
    [InlineData("open notepad", "notepad")]
    public void TryParse_LaunchPrefix_ReturnsLaunchCommand(string input, string expectedApp)
    {
        Assert.True(_parser.TryParse(input, out var command));
        Assert.NotNull(command);
        Assert.Equal(FastCommandKind.LaunchApp, command.Kind);
        Assert.Equal(expectedApp, command.AppName);
    }

    [Theory]
    [InlineData("scrolle runter", -120)]
    [InlineData("nach oben scrollen", 120)]
    [InlineData("scroll down", -120)]
    public void TryParse_Scroll_ReturnsDelta(string input, int expectedDelta)
    {
        Assert.True(_parser.TryParse(input, out var command));
        Assert.Equal(FastCommandKind.Scroll, command!.Kind);
        Assert.Equal(expectedDelta, command.ScrollDelta);
    }

    [Theory]
    [InlineData("drücke enter", "Enter")]
    [InlineData("tippe leertaste", "Space")]
    [InlineData("press esc", "Escape")]
    public void TryParse_Key_ResolvesAliases(string input, string expectedKey)
    {
        Assert.True(_parser.TryParse(input, out var command));
        Assert.Equal(FastCommandKind.PressKey, command!.Kind);
        Assert.Equal(expectedKey, command.Key);
    }

    [Fact]
    public void TryParse_NextTab_UsesShortcut()
    {
        Assert.True(_parser.TryParse("nächster Tab", out var command));
        Assert.Equal("Ctrl+Tab", command!.Key);
    }

    [Fact]
    public void TryParse_WindowAction_IsRecognized()
    {
        Assert.True(_parser.TryParse("minimiere das Fenster", out var command));
        Assert.Equal(FastCommandKind.WindowAction, command!.Kind);
        Assert.Equal("Minimize", command.WindowAction);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Fasse die Tabelle zusammen")]
    [InlineData("Öffne")]
    public void TryParse_UnknownOrIncomplete_ReturnsFalse(string input)
    {
        Assert.False(_parser.TryParse(input, out var command));
        Assert.Null(command);
    }
}
