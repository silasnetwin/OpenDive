using System.Runtime.InteropServices;
using OpenDive.Core.Display;

namespace OpenDive.Platform.Display;

/// <summary>
/// Physical-pixel monitor geometry from Win32. WPF DIP conversion happens in the UI layer.
/// </summary>
public sealed class WindowsMonitorService : IMonitorService
{
#pragma warning disable SYSLIB1054 // Callback + fixed-size native char array are clearer with DllImport here.
    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr deviceContext, ref NativeRect rect, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr deviceContext,
        IntPtr clipRect,
        MonitorEnumProc callback,
        IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx monitorInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
#pragma warning restore SYSLIB1054

    private const uint MonitorInfoPrimary = 0x00000001;
    private const int EffectiveDpi = 0;
    private const int ScreenWidthMetric = 0;
    private const int ScreenHeightMetric = 1;

    public IReadOnlyList<MonitorLayout> GetMonitors()
    {
        var monitors = new List<MonitorLayout>();
        MonitorEnumProc callback = (IntPtr monitor, IntPtr deviceContext, ref NativeRect clipRect, IntPtr data) =>
        {
            var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                return true;
            }

            var dpi = GetDpiForMonitor(monitor, EffectiveDpi, out var dpiX, out _) == 0 ? dpiX : 96;
            var bounds = info.Monitor.ToScreenRect();
            var workArea = info.WorkArea.ToScreenRect();
            if (workArea.Width <= 0 || workArea.Height <= 0)
            {
                workArea = bounds;
            }

            monitors.Add(new MonitorLayout(
                string.IsNullOrWhiteSpace(info.DeviceName) ? "\\\\.\\DISPLAY" : info.DeviceName.TrimEnd('\0'),
                bounds,
                workArea,
                dpi == 0 ? 96 : dpi,
                (info.Flags & MonitorInfoPrimary) != 0));

            return true;
        };

        if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero) && monitors.Count == 0)
        {
            var fallback = SystemParametersFallback();
            monitors.Add(fallback);
        }

        return monitors
            .OrderByDescending(monitor => monitor.IsPrimary)
            .ThenBy(monitor => monitor.Bounds.X)
            .ThenBy(monitor => monitor.Bounds.Y)
            .ToArray();
    }

    public ScreenPoint GetCursorPosition() =>
        GetCursorPos(out var point) ? new ScreenPoint(point.X, point.Y) : new ScreenPoint(0, 0);

    private static MonitorLayout SystemParametersFallback()
    {
        var width = Math.Max(1, GetSystemMetrics(ScreenWidthMetric));
        var height = Math.Max(1, GetSystemMetrics(ScreenHeightMetric));
        var bounds = new ScreenRect(0, 0, width, height);
        return new MonitorLayout("primary", bounds, bounds, 96, true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly ScreenRect ToScreenRect() =>
            new(Left, Top, Math.Max(0, Right - Left), Math.Max(0, Bottom - Top));
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public MonitorInfoEx()
        {
            Size = 0;
            Monitor = default;
            WorkArea = default;
            Flags = 0;
            DeviceName = string.Empty;
        }

        public int Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }
}
