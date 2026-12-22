using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using OpenDive.App.Views;
using OpenDive.Core.Display;

namespace OpenDive.App.Services;

/// <summary>
/// Positions the pill in physical pixels so mixed-DPI monitor layouts stay exact.
/// WPF still owns the content, DPI changes and drag behavior.
/// </summary>
public sealed partial class PillPositioner
{
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;

    private readonly IMonitorService _monitorService;

    public PillPositioner(IMonitorService monitorService)
    {
        _monitorService = monitorService ?? throw new ArgumentNullException(nameof(monitorService));
    }

    public void Position(PillWindow window, ScreenPoint? savedPosition)
    {
        ArgumentNullException.ThrowIfNull(window);
        var windowHandle = new WindowInteropHelper(window).Handle;
        if (windowHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("The pill window must be shown before it can be positioned.");
        }

        var monitors = _monitorService.GetMonitors();
        var cursor = _monitorService.GetCursorPosition();
        var targetMonitor = SelectInitialMonitor(monitors, cursor, savedPosition);
        var (width, height) = GetPixelSize(window, targetMonitor);
        var placement = PillPlacementCalculator.Calculate(monitors, cursor, width, height, savedPosition);

        var finalMonitor = monitors.FirstOrDefault(monitor => monitor.DeviceName == placement.MonitorDeviceName)
            ?? targetMonitor;
        if (finalMonitor.Dpi != targetMonitor.Dpi)
        {
            (width, height) = GetPixelSize(window, finalMonitor);
            placement = PillPlacementCalculator.Calculate(monitors, cursor, width, height, savedPosition);
        }

        if (!SetWindowPos(
                windowHandle,
                HwndTopmost,
                placement.Bounds.X,
                placement.Bounds.Y,
                placement.Bounds.Width,
                placement.Bounds.Height,
                SwpNoActivate | SwpShowWindow))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Die Pill konnte nicht positioniert werden.");
        }
    }

    public bool TryGetBounds(Window window, out ScreenRect bounds)
    {
        bounds = default;
        var windowHandle = new WindowInteropHelper(window).Handle;
        if (windowHandle == IntPtr.Zero || !GetWindowRect(windowHandle, out var rect))
        {
            return false;
        }

        bounds = new ScreenRect(
            rect.Left,
            rect.Top,
            Math.Max(0, rect.Right - rect.Left),
            Math.Max(0, rect.Bottom - rect.Top));
        return bounds.Width > 0 && bounds.Height > 0;
    }

    private static MonitorLayout SelectInitialMonitor(
        IReadOnlyList<MonitorLayout> monitors,
        ScreenPoint cursor,
        ScreenPoint? savedPosition)
    {
        if (savedPosition is { } saved)
        {
            var savedMonitor = monitors.FirstOrDefault(monitor => monitor.Bounds.Contains(saved));
            if (savedMonitor is not null)
            {
                return savedMonitor;
            }
        }

        return monitors.FirstOrDefault(monitor => monitor.Bounds.Contains(cursor))
            ?? monitors.FirstOrDefault(monitor => monitor.IsPrimary)
            ?? monitors[0];
    }

    private static (int Width, int Height) GetPixelSize(Window window, MonitorLayout monitor)
    {
        var widthDip = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
        var heightDip = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
        var scale = monitor.Dpi / 96.0;
        return (
            Math.Max(1, (int)Math.Round(widthDip * scale)),
            Math.Max(1, (int)Math.Round(heightDip * scale)));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        IntPtr windowHandle,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);
}
