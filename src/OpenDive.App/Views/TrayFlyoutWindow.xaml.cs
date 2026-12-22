using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using OpenDive.App.ViewModels;

namespace OpenDive.App.Views;

public partial class TrayFlyoutWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private readonly TrayFlyoutViewModel _viewModel;

    public TrayFlyoutWindow(
        PillViewModel pill,
        Action openPill,
        Action openSettings,
        Action exit)
    {
        ArgumentNullException.ThrowIfNull(pill);
        ArgumentNullException.ThrowIfNull(openPill);
        ArgumentNullException.ThrowIfNull(openSettings);
        ArgumentNullException.ThrowIfNull(exit);
        InitializeComponent();
        _viewModel = new TrayFlyoutViewModel(pill);
        DataContext = _viewModel;
        _viewModel.OpenPillRequested += (_, _) =>
        {
            Hide();
            openPill();
        };
        _viewModel.SettingsRequested += (_, _) =>
        {
            Hide();
            openSettings();
        };
        _viewModel.ExitRequested += (_, _) =>
        {
            Hide();
            exit();
        };
        SourceInitialized += OnSourceInitialized;
    }

    /// <summary>Anchors the flyout above the taskbar in the primary work area.</summary>
    public void ShowNearTray()
    {
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left, area.Right - Width - 10);
        Top = Math.Max(area.Top, area.Bottom - Height - 10);
        Show();
        Activate();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, GwlExStyle);
        _ = SetWindowLong(handle, GwlExStyle, style | WsExToolWindow);
    }

    private void OnDeactivated(object? sender, EventArgs e) => Hide();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr handle, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr handle, int index, int value);
}
