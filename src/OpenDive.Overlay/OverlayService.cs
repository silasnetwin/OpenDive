using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Display;
using OpenDive.Platform.Windows;

namespace OpenDive.Overlay;

/// <summary>
/// Owns one click-through overlay window per monitor and keeps them synchronized with
/// display changes and the secure desktop. All window work stays on the WPF dispatcher.
/// </summary>
public sealed class OverlayService : IDisposable
{
    private readonly IMonitorService _monitorService;
    private readonly ILogger<OverlayService> _logger;
    private readonly OverlayLayoutEngine _layoutEngine = new();
    private readonly Dictionary<string, OverlayWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _syncTimer;
    private readonly DispatcherTimer _hideTimer;
    private OverlayScene? _scene;
    private bool _disposed;

    public OverlayService(
        IMonitorService monitorService,
        ILogger<OverlayService> logger)
    {
        _monitorService = monitorService ?? throw new ArgumentNullException(nameof(monitorService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        _syncTimer = new DispatcherTimer(
            TimeSpan.FromSeconds(2),
            DispatcherPriority.Background,
            OnSyncTick,
            _dispatcher);
        _syncTimer.Stop();
        _hideTimer = new DispatcherTimer(
            TimeSpan.FromSeconds(2),
            DispatcherPriority.Background,
            (_, _) => Hide(),
            _dispatcher);
        _hideTimer.Stop();
    }

    public bool IsVisible => _scene is { IsEmpty: false } && _windows.Values.Any(window => window.IsVisible);

    public void Show(OverlayScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(() => Show(scene));
            return;
        }

        if (_disposed)
        {
            return;
        }

        _hideTimer.Stop();
        if (scene.IsEmpty || SecureDesktopDetector.IsSecureDesktopActive())
        {
            Hide();
            return;
        }

        _scene = scene;
        SyncWindows();
        ApplyScene();
        _syncTimer.Start();
    }

    public void ShowTemporary(OverlayScene scene, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(() => ShowTemporary(scene, duration));
            return;
        }

        Show(scene);
        _hideTimer.Interval = duration;
        _hideTimer.Start();
    }

    public void Hide()
    {
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(Hide);
            return;
        }

        _scene = null;
        _syncTimer.Stop();
        _hideTimer.Stop();
        foreach (var window in _windows.Values)
        {
            window.Clear();
            if (window.IsVisible)
            {
                window.Hide();
            }
        }
    }

    private void ApplyScene()
    {
        if (_scene is null)
        {
            return;
        }

        foreach (var window in _windows.Values)
        {
            window.UpdateScene(_scene, _layoutEngine);
            if (!window.IsVisible)
            {
                window.Show();
            }

            window.Position();
        }
    }

    private void SyncWindows()
    {
        var monitors = _monitorService.GetMonitors();
        var live = monitors.Select(monitor => monitor.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var stale in _windows.Keys.Where(name => !live.Contains(name)).ToArray())
        {
            _windows[stale].Close();
            _windows.Remove(stale);
        }

        foreach (var monitor in monitors)
        {
            if (_windows.TryGetValue(monitor.DeviceName, out var existing))
            {
                if (existing.Matches(monitor))
                {
                    continue;
                }

                existing.Close();
                _windows.Remove(monitor.DeviceName);
            }

            try
            {
                _windows[monitor.DeviceName] = new OverlayWindow(monitor);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Overlay window for {Monitor} could not be created.", monitor.DeviceName);
            }
        }
    }

    private void OnSyncTick(object? sender, EventArgs e)
    {
        if (_scene is null)
        {
            _syncTimer.Stop();
            return;
        }

        if (SecureDesktopDetector.IsSecureDesktopActive())
        {
            Hide();
            return;
        }

        SyncWindows();
        ApplyScene();
    }

    public void Dispose()
    {
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(Dispose);
            return;
        }

        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _syncTimer.Stop();
        _hideTimer.Stop();
        foreach (var window in _windows.Values)
        {
            window.Clear();
            window.Close();
        }

        _windows.Clear();
        _scene = null;
    }
}
