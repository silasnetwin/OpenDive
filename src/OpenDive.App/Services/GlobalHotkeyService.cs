using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using OpenDive.Core.Hotkeys;

namespace OpenDive.App.Services;

/// <summary>
/// Registers one global hotkey on a message-only window.
/// </summary>
public sealed partial class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x4F44;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private readonly HwndSource _source;
    private bool _registered;

    public GlobalHotkeyService(HotkeyGesture gesture)
    {
        ArgumentNullException.ThrowIfNull(gesture);
        _source = new HwndSource(0, 0, 0, 0, 0, "OpenDive.HotkeySink", new IntPtr(-3));
        _source.AddHook(WndProc);

        var (modifiers, virtualKey) = ToWin32(gesture);
        if (!RegisterHotKey(_source.Handle, HotkeyId, modifiers | ModNoRepeat, virtualKey))
        {
            var error = Marshal.GetLastWin32Error();
            _source.RemoveHook(WndProc);
            _source.Dispose();
            throw new Win32Exception(error, $"Der globale Hotkey '{gesture}' konnte nicht registriert werden.");
        }

        _registered = true;
    }

    public event EventHandler? Pressed;

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private static (uint Modifiers, uint VirtualKey) ToWin32(HotkeyGesture gesture)
    {
        var modifiers = 0u;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            modifiers |= 0x0002;
        }

        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            modifiers |= 0x0001;
        }

        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            modifiers |= 0x0004;
        }

        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Windows))
        {
            modifiers |= 0x0008;
        }

        var converted = new KeyConverter().ConvertFromString(gesture.Key);
        if (converted is not Key key)
        {
            throw new ArgumentException($"Unbekannte Taste '{gesture.Key}'.", nameof(gesture));
        }

        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey == 0)
        {
            throw new ArgumentException($"Taste '{gesture.Key}' hat keinen Windows-Virtual-Key.", nameof(gesture));
        }

        return (modifiers, virtualKey);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr windowHandle, int id);

    public void Dispose()
    {
        if (_registered)
        {
            _ = UnregisterHotKey(_source.Handle, HotkeyId);
            _registered = false;
        }

        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
