using System.Windows.Media.Imaging;
using H.NotifyIcon;
using OpenDive.Core;

namespace OpenDive.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly TaskbarIcon _trayIcon;

    public TrayIconService(Action showPill, Action showFlyout)
    {
        ArgumentNullException.ThrowIfNull(showPill);
        ArgumentNullException.ThrowIfNull(showFlyout);

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = $"{AppInfo.Name} – bereit",
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute)),
        };
        _trayIcon.TrayLeftMouseUp += (_, _) => showPill();
        _trayIcon.TrayRightMouseUp += (_, _) => showFlyout();
    }

    public void Initialize() => _trayIcon.ForceCreate();

    public void SetStatus(string status) => _trayIcon.ToolTipText = $"{AppInfo.Name} – {status}";

    public void Dispose() => _trayIcon.Dispose();
}
