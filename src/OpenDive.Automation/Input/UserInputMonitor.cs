using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace OpenDive.Automation.Input;

public enum UserInputKind
{
    Keyboard,
    Mouse,
}

public sealed record UserInputEventArgs(UserInputKind Kind, DateTimeOffset Timestamp);

/// <summary>
/// Global low-level hooks on a dedicated message-loop thread. Only our own marked
/// SendInput events are ignored; any other input counts as user activity.
/// </summary>
public sealed class UserInputMonitor : IDisposable
{
    private const double MouseMoveThresholdPx = 6;
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const uint WmKeyDown = 0x0100;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmMouseMove = 0x0200;
    private const uint WmQuit = 0x0012;
    private const uint VkEscape = 0x1B;

    private readonly ILogger<UserInputMonitor> _logger;
    private readonly Thread _hookThread;
    private readonly ManualResetEventSlim _started = new(false);
    private readonly LowLevelKeyboardProc _keyboardProc;
    private readonly LowLevelMouseProc _mouseProc;
    private IntPtr _keyboardHook;
    private IntPtr _mouseHook;
    private uint _hookThreadId;
    private readonly DoubleEscapeDetector _doubleEscape = new();
    private NativePoint _lastMousePosition;
    private double _mouseDistance;
    private volatile bool _armed;
    private volatile bool _stopping;

    public UserInputMonitor(ILogger<UserInputMonitor> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
        _hookThread = new Thread(HookThreadMain)
        {
            IsBackground = true,
            Name = "OpenDive.Input Hooks",
        };
        _hookThread.Start();

        if (!_started.Wait(TimeSpan.FromSeconds(3)))
        {
            StartupError = new TimeoutException("The input hook thread did not start in time.");
            IsOperational = false;
            return;
        }

        IsOperational = StartupError is null;
    }

    public bool IsOperational { get; private set; }

    public Exception? StartupError { get; private set; }

    public event EventHandler<UserInputEventArgs>? UserInputDetected;

    public event EventHandler? EmergencyStopRequested;

    public void Arm()
    {
        _doubleEscape.Reset();
        _armed = true;
    }

    public void Disarm()
    {
        _armed = false;
        _doubleEscape.Reset();
    }

    public void EnsureOperational()
    {
        if (!IsOperational)
        {
            throw new InvalidOperationException(
                $"Global input hooks are not available: {StartupError?.Message ?? "unknown error"}");
        }
    }

    private void HookThreadMain()
    {
        IntPtr module = IntPtr.Zero;
        try
        {
            _hookThreadId = GetCurrentThreadId();
            module = GetModuleHandle(null);
            _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardProc, module, 0);
            _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseProc, module, 0);
            if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
            {
                StartupError = new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Could not install the global keyboard/mouse hooks.");
                _started.Set();
                return;
            }

            _started.Set();
            while (!_stopping && GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                _ = TranslateMessage(ref message);
                _ = DispatchMessage(ref message);
            }
        }
        catch (Exception exception)
        {
            StartupError ??= exception;
            _started.Set();
        }
        finally
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                _ = UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }

            if (_mouseHook != IntPtr.Zero)
            {
                _ = UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && !_stopping)
        {
            try
            {
                var data = Marshal.PtrToStructure<KeyboardHookData>(lParam);
                var message = (uint)wParam.ToInt64();
                if (data.ExtraInfo != InjectedInputMarker.Value
                    && (message == WmKeyDown || message == WmSysKeyDown))
                {
                    if (data.VirtualKey == VkEscape && _armed)
                    {
                        if (_doubleEscape.Register(Stopwatch.GetTimestamp()))
                        {
                            EmergencyStopRequested?.Invoke(this, EventArgs.Empty);
                        }
                    }
                    else
                    {
                        _doubleEscape.Reset();
                        UserInputDetected?.Invoke(
                            this,
                            new UserInputEventArgs(UserInputKind.Keyboard, DateTimeOffset.UtcNow));
                    }
                }
            }
            catch (Exception exception)
            {
                _logger.LogTrace(exception, "Keyboard hook could not read its event data.");
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && !_stopping)
        {
            try
            {
                var data = Marshal.PtrToStructure<MouseHookData>(lParam);
                if (data.ExtraInfo != InjectedInputMarker.Value)
                {
                    var message = (uint)wParam.ToInt64();
                    if (message == WmMouseMove)
                    {
                        if (_lastMousePosition.X != 0 || _lastMousePosition.Y != 0)
                        {
                            var dx = data.Point.X - _lastMousePosition.X;
                            var dy = data.Point.Y - _lastMousePosition.Y;
                            _mouseDistance += Math.Sqrt((dx * dx) + (dy * dy));
                        }

                        _lastMousePosition = data.Point;
                        if (_mouseDistance >= MouseMoveThresholdPx)
                        {
                            _mouseDistance = 0;
                            UserInputDetected?.Invoke(
                                this,
                                new UserInputEventArgs(UserInputKind.Mouse, DateTimeOffset.UtcNow));
                        }
                    }
                    else
                    {
                        _lastMousePosition = data.Point;
                        _mouseDistance = 0;
                        UserInputDetected?.Invoke(
                            this,
                            new UserInputEventArgs(UserInputKind.Mouse, DateTimeOffset.UtcNow));
                    }
                }
            }
            catch (Exception exception)
            {
                _logger.LogTrace(exception, "Mouse hook could not read its event data.");
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        if (_hookThreadId != 0)
        {
            _ = PostThreadMessage(_hookThreadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        _ = _hookThread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseHookData
    {
        public NativePoint Point;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr WindowHandle;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public NativePoint Point;
        public uint Private;
    }

#pragma warning disable SYSLIB1054 // Delegates and message structs are clearer with DllImport here.
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId,
        Delegate callback,
        IntPtr moduleHandle,
        uint threadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hookHandle,
        int code,
        IntPtr wParam,
        IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(
        out NativeMessage message,
        IntPtr windowHandle,
        uint messageFilterMin,
        uint messageFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(ref NativeMessage message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref NativeMessage message);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(
        uint threadId,
        uint message,
        IntPtr wParam,
        IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
#pragma warning restore SYSLIB1054
}
