using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using OpenDive.Core;

namespace OpenDive.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly TaskbarIcon _trayIcon;

    public TrayIconService(Action showPill, Action showSettings, Action exit)
    {
        ArgumentNullException.ThrowIfNull(showPill);
        ArgumentNullException.ThrowIfNull(showSettings);
        ArgumentNullException.ThrowIfNull(exit);

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = $"{AppInfo.Name} – bereit",
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute)),
            ContextMenu = BuildContextMenu(showPill, showSettings, exit),
        };
        _trayIcon.TrayLeftMouseUp += (_, _) => showPill();
    }

    public void Initialize() => _trayIcon.ForceCreate();

    public void SetStatus(string status) => _trayIcon.ToolTipText = $"{AppInfo.Name} – {status}";

    private static ContextMenu BuildContextMenu(Action showPill, Action showSettings, Action exit)
    {
        var menu = new ContextMenu
        {
            Background = new SolidColorBrush(Color.FromRgb(21, 28, 44)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Foreground = Brushes.White,
        };

        menu.Items.Add(CreateMenuItem("OpenDive anzeigen", showPill));
        menu.Items.Add(CreateMenuItem("Einstellungen", showSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Beenden", exit));
        return menu;
    }

    private static MenuItem CreateMenuItem(string header, Action action)
    {
        var item = new MenuItem { Header = header, Foreground = Brushes.White };
        item.Click += (_, _) => action();
        return item;
    }

    public void Dispose() => _trayIcon.Dispose();
}
