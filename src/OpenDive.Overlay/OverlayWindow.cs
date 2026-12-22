using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using OpenDive.Core.Display;

namespace OpenDive.Overlay;

/// <summary>
/// One click-through, non-activating topmost window for a single monitor.
/// </summary>
internal sealed partial class OverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x20;
    private const long WsExToolWindow = 0x80;
    private const long WsExNoActivate = 0x08000000;
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpFrameChanged = 0x0020;

    private readonly MonitorLayout _monitor;
    private readonly OverlayCanvas _canvas = new();
    private readonly DispatcherTimer _animationTimer;
    private double _animationSeconds;

    public OverlayWindow(MonitorLayout monitor)
    {
        _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        var scale = Math.Max(0.5, monitor.Dpi / 96.0);
        Width = monitor.Bounds.Width / scale;
        Height = monitor.Bounds.Height / scale;
        Left = 0;
        Top = 0;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = _canvas;
        _animationTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(33),
            DispatcherPriority.Render,
            OnAnimationTick,
            Dispatcher);
        _animationTimer.Stop();
        SourceInitialized += OnSourceInitialized;
        Closed += (_, _) => _animationTimer.Stop();
    }

    public MonitorLayout Monitor => _monitor;

    public bool Matches(MonitorLayout monitor) =>
        monitor.DeviceName.Equals(_monitor.DeviceName, StringComparison.OrdinalIgnoreCase)
        && monitor.Bounds == _monitor.Bounds
        && monitor.Dpi == _monitor.Dpi;

    public void UpdateScene(OverlayScene scene, OverlayLayoutEngine layout)
    {
        var frame = layout.Project(scene, _monitor);
        _canvas.UpdateFrame(frame);
        if (frame.HasAnimation)
        {
            if (!_animationTimer.IsEnabled)
            {
                _animationTimer.Start();
            }
        }
        else
        {
            _animationTimer.Stop();
            _animationSeconds = 0;
            _canvas.SetAnimationTime(0);
        }
    }

    public void Clear()
    {
        _animationTimer.Stop();
        _animationSeconds = 0;
        _canvas.UpdateFrame(new MonitorOverlayFrame(_monitor, Width, Height, []));
    }

    public void Position()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        _ = SetWindowPos(
            handle,
            HwndTopmost,
            _monitor.Bounds.X,
            _monitor.Bounds.Y,
            _monitor.Bounds.Width,
            _monitor.Bounds.Height,
            SwpNoActivate | SwpShowWindow | SwpFrameChanged);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
        _ = SetWindowLongPtr(
            handle,
            GwlExStyle,
            new IntPtr(style | WsExTransparent | WsExToolWindow | WsExNoActivate));
        Position();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        _animationSeconds += 0.033;
        _canvas.SetAnimationTime(_animationSeconds);
    }

    [LibraryImport("user32.dll", SetLastError = true, EntryPoint = "GetWindowLongPtrW")]
    private static partial IntPtr GetWindowLongPtr(IntPtr windowHandle, int index);

    [LibraryImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLongPtrW")]
    private static partial IntPtr SetWindowLongPtr(IntPtr windowHandle, int index, IntPtr newValue);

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
}
