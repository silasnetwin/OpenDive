using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Automation.Input;

/// <summary>
/// Windows SendInput implementation. Every event carries the OpenDive marker so
/// the user-input monitor can ignore our own synthetic activity.
/// </summary>
public sealed partial class SendInputBackend : IInputBackend
{
    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;
    private const uint MouseMove = 0x0001;
    private const uint MouseLeftDown = 0x0002;
    private const uint MouseLeftUp = 0x0004;
    private const uint MouseRightDown = 0x0008;
    private const uint MouseRightUp = 0x0010;
    private const uint MouseMiddleDown = 0x0020;
    private const uint MouseMiddleUp = 0x0040;
    private const uint MouseWheel = 0x0800;
    private const uint MouseAbsolute = 0x8000;
    private const uint MouseVirtualDesk = 0x4000;
    private const uint KeyExtended = 0x0001;
    private const uint KeyUp = 0x0002;
    private const uint KeyUnicode = 0x0004;
    private const int VirtualScreenX = 76;
    private const int VirtualScreenY = 77;
    private const int VirtualScreenWidth = 78;
    private const int VirtualScreenHeight = 79;
    private const ushort VkShift = 0x10;
    private const ushort VkControl = 0x11;
    private const ushort VkAlt = 0x12;
    private const ushort VkLeftWindows = 0x5B;
    private const ushort VkLeftButton = 0x01;
    private const ushort VkRightButton = 0x02;
    private const ushort VkMiddleButton = 0x04;

    private readonly ILogger<SendInputBackend> _logger;
    private readonly object _inputGate = new();

    static SendInputBackend()
    {
        var expected = IntPtr.Size == 8 ? 40 : 28;
        var actual = Marshal.SizeOf<NativeInput>();
        if (actual != expected)
        {
            throw new InvalidOperationException(
                $"SendInput INPUT layout is {actual} bytes; expected {expected}.");
        }
    }

    public SendInputBackend(ILogger<SendInputBackend> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task MovePointerAsync(
        ScreenPoint point,
        InputMotionOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var path = MousePathGenerator.Generate(
            GetCursorPosition(),
            point,
            new MousePathOptions(
                options.Speed,
                options.Humanize,
                options.CurveIntensity,
                Random.Shared.Next()));
        foreach (var pathPoint in path.Points)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SendMouseMove(pathPoint);
            await Task.Delay(path.StepDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task ClickAsync(
        PointerButton button,
        int clickCount,
        CancellationToken cancellationToken = default)
    {
        if (clickCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(clickCount));
        }

        for (var click = 0; click < clickCount; click++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SendMouseButton(button, down: true);
            await Task.Delay(30, cancellationToken).ConfigureAwait(false);
            SendMouseButton(button, down: false);
            if (click < clickCount - 1)
            {
                await Task.Delay(80, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task DragAsync(
        ScreenPoint start,
        ScreenPoint end,
        PointerButton button,
        InputMotionOptions options,
        CancellationToken cancellationToken = default)
    {
        await MovePointerAsync(start, options, cancellationToken).ConfigureAwait(false);
        SendMouseButton(button, down: true);
        try
        {
            await MovePointerAsync(end, options, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            SendMouseButton(button, down: false);
        }
    }

    public async Task TypeTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var batch = new List<NativeInput>(64);
        foreach (var character in text)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (character is '\r')
            {
                continue;
            }

            if (character is '\n' or '\t')
            {
                Flush(batch);
                await PressKeyAsync(character == '\n' ? "Enter" : "Tab", cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (character < 0x20)
            {
                continue;
            }

            batch.Add(CreateUnicode(character, keyUp: false));
            batch.Add(CreateUnicode(character, keyUp: true));
            if (batch.Count >= 64)
            {
                Flush(batch);
            }
        }

        Flush(batch);
    }

    public Task PressKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!KeyChord.TryParse(key, out var chord))
        {
            throw new ArgumentException($"Unsupported key or chord '{key}'.", nameof(key));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var inputs = new List<NativeInput>(chord.ModifierVirtualKeys.Count * 2 + 2);
        foreach (var modifier in chord.ModifierVirtualKeys)
        {
            inputs.Add(CreateKey(modifier, extended: modifier == VkLeftWindows, keyUp: false));
        }

        inputs.Add(CreateKey(chord.VirtualKey, chord.Extended, keyUp: false));
        inputs.Add(CreateKey(chord.VirtualKey, chord.Extended, keyUp: true));
        for (var index = chord.ModifierVirtualKeys.Count - 1; index >= 0; index--)
        {
            var modifier = chord.ModifierVirtualKeys[index];
            inputs.Add(CreateKey(modifier, extended: modifier == VkLeftWindows, keyUp: true));
        }

        Send(inputs.ToArray());
        return Task.CompletedTask;
    }

    public Task ScrollAsync(int delta, CancellationToken cancellationToken = default)
    {
        if (delta == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(delta));
        }

        cancellationToken.ThrowIfCancellationRequested();
        Send(CreateMouse(MouseWheel, mouseData: unchecked((uint)delta)));
        return Task.CompletedTask;
    }

    public Task ReleaseAllAsync()
    {
        var inputs = new[]
        {
            CreateKey(VkShift, extended: false, keyUp: true),
            CreateKey(VkControl, extended: false, keyUp: true),
            CreateKey(VkAlt, extended: false, keyUp: true),
            CreateKey(VkLeftWindows, extended: true, keyUp: true),
            CreateMouse(MouseLeftUp),
            CreateMouse(MouseRightUp),
            CreateMouse(MouseMiddleUp),
        };

        try
        {
            Send(inputs);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not release all synthetic input.");
        }

        return Task.CompletedTask;
    }

    private void Flush(List<NativeInput> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }

        Send(batch.ToArray());
        batch.Clear();
    }

    private void SendMouseMove(ScreenPoint point)
    {
        var left = GetSystemMetrics(VirtualScreenX);
        var top = GetSystemMetrics(VirtualScreenY);
        var width = Math.Max(1, GetSystemMetrics(VirtualScreenWidth));
        var height = Math.Max(1, GetSystemMetrics(VirtualScreenHeight));
        var normalizedX = (int)Math.Round((point.X - left) * 65535.0 / Math.Max(1, width - 1));
        var normalizedY = (int)Math.Round((point.Y - top) * 65535.0 / Math.Max(1, height - 1));
        Send(CreateMouse(
            MouseMove | MouseAbsolute | MouseVirtualDesk,
            normalizedX,
            normalizedY));
    }

    private void SendMouseButton(PointerButton button, bool down)
    {
        var flag = (button, down) switch
        {
            (PointerButton.Left, true) => MouseLeftDown,
            (PointerButton.Left, false) => MouseLeftUp,
            (PointerButton.Right, true) => MouseRightDown,
            (PointerButton.Right, false) => MouseRightUp,
            (PointerButton.Middle, true) => MouseMiddleDown,
            _ => MouseMiddleUp,
        };
        Send(CreateMouse(flag));
    }

    private static ScreenPoint GetCursorPosition() =>
        GetCursorPos(out var point) ? new ScreenPoint(point.X, point.Y) : new ScreenPoint(0, 0);

    private unsafe void Send(params NativeInput[] inputs)
    {
        if (inputs.Length == 0)
        {
            return;
        }

        lock (_inputGate)
        {
            fixed (NativeInput* pointer = inputs)
            {
                var sent = SendInput((uint)inputs.Length, pointer, sizeof(NativeInput));
                if (sent != inputs.Length)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
            }
        }
    }

    private static NativeInput CreateMouse(uint flags, int x = 0, int y = 0, uint mouseData = 0) =>
        new()
        {
            Type = InputMouse,
            Data = new NativeInputUnion
            {
                Mouse = new NativeMouseInput
                {
                    Dx = x,
                    Dy = y,
                    MouseData = mouseData,
                    Flags = flags,
                    ExtraInfo = InjectedInputMarker.Value,
                },
            },
        };

    private static NativeInput CreateKey(ushort virtualKey, bool extended, bool keyUp) =>
        new()
        {
            Type = InputKeyboard,
            Data = new NativeInputUnion
            {
                Keyboard = new NativeKeyboardInput
                {
                    VirtualKey = virtualKey,
                    Flags = (extended ? KeyExtended : 0) | (keyUp ? KeyUp : 0),
                    ExtraInfo = InjectedInputMarker.Value,
                },
            },
        };

    private static NativeInput CreateUnicode(char character, bool keyUp) =>
        new()
        {
            Type = InputKeyboard,
            Data = new NativeInputUnion
            {
                Keyboard = new NativeKeyboardInput
                {
                    ScanCode = character,
                    Flags = KeyUnicode | (keyUp ? KeyUp : 0),
                    ExtraInfo = InjectedInputMarker.Value,
                },
            },
        };

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeInput
    {
        public uint Type;
        public NativeInputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct NativeInputUnion
    {
        [FieldOffset(0)]
        public NativeMouseInput Mouse;

        [FieldOffset(0)]
        public NativeKeyboardInput Keyboard;

        [FieldOffset(0)]
        public NativeHardwareInput Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeKeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeHardwareInput
    {
        public uint Message;
        public ushort ParameterLow;
        public ushort ParameterHigh;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial uint SendInput(uint numberOfInputs, NativeInput* inputs, int sizeOfInput);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);
}
