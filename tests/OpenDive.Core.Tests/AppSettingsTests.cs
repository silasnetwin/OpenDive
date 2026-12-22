using OpenDive.Core.Settings;

namespace OpenDive.Core.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void Defaults_AreValidAndHaveNoSavedPillPosition()
    {
        var settings = new AppSettings();

        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.True(settings.General.StartMinimized);
        Assert.Equal("Ctrl+Shift+Space", settings.General.TogglePillHotkey);
        Assert.False(settings.Pill.HasSavedPosition);
    }

    [Fact]
    public void HasSavedPosition_RequiresBothCoordinates()
    {
        Assert.False((new PillSettings { Left = 10 }).HasSavedPosition);
        Assert.False((new PillSettings { Top = 10 }).HasSavedPosition);
        Assert.True((new PillSettings { Left = 10, Top = 20 }).HasSavedPosition);
    }
}
