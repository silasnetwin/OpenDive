using OpenDive.Core;
using OpenDive.Core.Settings;
using OpenDive.Platform;

namespace OpenDive.App.ViewModels;

public sealed class SettingsWindowViewModel
{
    public SettingsWindowViewModel(AppPaths paths, AppSettings settings)
    {
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        ArgumentNullException.ThrowIfNull(settings);
        HotkeyText = settings.General.TogglePillHotkey;
        VersionText = $"{AppInfo.Name} {AppInfo.VersionText}";
    }

    public AppPaths Paths { get; }

    public string HotkeyText { get; }

    public string VersionText { get; }
}
