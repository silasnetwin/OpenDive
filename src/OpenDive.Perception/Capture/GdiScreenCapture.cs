using System.Runtime.InteropServices;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.Capture;

/// <summary>
/// Last-resort GDI capture for outputs where desktop duplication is unavailable.
/// </summary>
internal static partial class GdiScreenCapture
{
    private const uint SourceCopy = 0x00CC0020;
    private const uint CaptureBlt = 0x40000000;
    private const uint DibRgbColors = 0;

    public static CapturedFrame Capture(MonitorLayout monitor)
    {
        var width = monitor.Bounds.Width;
        var height = monitor.Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException($"Monitor '{monitor.DeviceName}' has an invalid size.");
        }

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            throw new InvalidOperationException("GetDC failed.");
        }

        IntPtr memoryDc = IntPtr.Zero;
        IntPtr bitmap = IntPtr.Zero;
        IntPtr previousBitmap = IntPtr.Zero;
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            bitmap = CreateCompatibleBitmap(screenDc, width, height);
            if (memoryDc == IntPtr.Zero || bitmap == IntPtr.Zero)
            {
                throw new InvalidOperationException("GDI capture resources could not be created.");
            }

            previousBitmap = SelectObject(memoryDc, bitmap);
            if (BitBlt(
                    memoryDc,
                    0,
                    0,
                    width,
                    height,
                    screenDc,
                    monitor.Bounds.X,
                    monitor.Bounds.Y,
                    SourceCopy | CaptureBlt) == 0)
            {
                throw new InvalidOperationException("BitBlt failed.");
            }

            var stride = width * 4;
            var pixels = new byte[stride * height];
            var info = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = 0,
                    SizeImage = (uint)pixels.Length,
                },
            };

            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                if (GetDIBits(
                        memoryDc,
                        bitmap,
                        0,
                        (uint)height,
                        pinned.AddrOfPinnedObject(),
                        ref info,
                        DibRgbColors) == 0)
                {
                    throw new InvalidOperationException("GetDIBits failed.");
                }
            }
            finally
            {
                pinned.Free();
            }

            return new CapturedFrame(
                monitor,
                width,
                height,
                stride,
                pixels,
                [new ScreenRect(0, 0, width, height)],
                [],
                IsProtectedContent: false,
                UsedFallback: true,
                CapturedAt: DateTimeOffset.UtcNow);
        }
        finally
        {
            if (memoryDc != IntPtr.Zero && previousBitmap != IntPtr.Zero)
            {
                _ = SelectObject(memoryDc, previousBitmap);
            }

            if (bitmap != IntPtr.Zero)
            {
                _ = DeleteObject(bitmap);
            }

            if (memoryDc != IntPtr.Zero)
            {
                _ = DeleteDC(memoryDc);
            }

            _ = ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr windowHandle);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr windowHandle, IntPtr deviceContext);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr deviceContext);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleBitmap(IntPtr deviceContext, int width, int height);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr deviceContext, IntPtr graphicsObject);

    [LibraryImport("gdi32.dll")]
    private static partial int BitBlt(
        IntPtr destination,
        int x,
        int y,
        int width,
        int height,
        IntPtr source,
        int sourceX,
        int sourceY,
        uint rasterOperation);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(
        IntPtr deviceContext,
        IntPtr bitmap,
        uint start,
        uint lines,
        IntPtr bits,
        ref BitmapInfo bitmapInfo,
        uint usage);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr graphicsObject);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr deviceContext);
}
