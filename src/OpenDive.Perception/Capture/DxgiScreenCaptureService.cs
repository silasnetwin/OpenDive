using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using DxgiResultCode = Vortice.DXGI.ResultCode;

namespace OpenDive.Perception.Capture;

/// <summary>
/// Per-monitor DXGI Desktop Duplication with a GDI fallback. Frames are full copies
/// for now; dirty and move rectangles are preserved for later incremental consumers.
/// </summary>
public sealed class DxgiScreenCaptureService : IScreenCaptureService
{
    private readonly IMonitorService _monitorService;
    private readonly ILogger<DxgiScreenCaptureService> _logger;
    private readonly FrameBroker _frameBroker;
    private readonly Dictionary<string, CaptureSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sessionsGate = new();
    private bool _disposed;

    public DxgiScreenCaptureService(
        IMonitorService monitorService,
        ILogger<DxgiScreenCaptureService> logger,
        FrameBroker frameBroker)
    {
        _monitorService = monitorService ?? throw new ArgumentNullException(nameof(monitorService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _frameBroker = frameBroker ?? throw new ArgumentNullException(nameof(frameBroker));
    }

    public ScreenCaptureResult Capture(ScreenCaptureOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var monitors = _monitorService.GetMonitors();
        PruneSessions(monitors);
        var frames = new List<CapturedFrame>(monitors.Count);
        var warnings = new List<string>();

        foreach (var monitor in monitors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CapturedFrame? frame = null;
            try
            {
                var session = GetOrCreateSession(monitor);
                frame = session.Capture(options.TimeoutMilliseconds, options.IncludeDirtyRects, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                warnings.Add($"{monitor.DeviceName}: DXGI capture failed ({exception.GetType().Name}: {exception.Message})");
                _logger.LogWarning(exception, "DXGI capture failed for {Monitor}; falling back to GDI.", monitor.DeviceName);
                RemoveSession(monitor.DeviceName);
            }

            if (frame is null)
            {
                try
                {
                    frame = GdiScreenCapture.Capture(monitor);
                }
                catch (Exception exception)
                {
                    warnings.Add($"{monitor.DeviceName}: GDI fallback failed ({exception.Message})");
                    _logger.LogWarning(exception, "GDI fallback failed for {Monitor}.", monitor.DeviceName);
                }
            }

            if (frame is not null)
            {
                frames.Add(frame);
                _frameBroker.Publish(frame);
            }
        }

        return new ScreenCaptureResult(frames, warnings);
    }

    private CaptureSession GetOrCreateSession(MonitorLayout monitor)
    {
        lock (_sessionsGate)
        {
            if (_sessions.TryGetValue(monitor.DeviceName, out var existing))
            {
                if (existing.Matches(monitor))
                {
                    return existing;
                }

                existing.Dispose();
                _sessions.Remove(monitor.DeviceName);
            }

            var created = CaptureSession.Create(monitor);
            _sessions[monitor.DeviceName] = created;
            return created;
        }
    }

    private void PruneSessions(IReadOnlyList<MonitorLayout> monitors)
    {
        var live = monitors.Select(monitor => monitor.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        lock (_sessionsGate)
        {
            foreach (var stale in _sessions.Keys.Where(name => !live.Contains(name)).ToArray())
            {
                _sessions[stale].Dispose();
                _sessions.Remove(stale);
            }
        }
    }

    private void RemoveSession(string deviceName)
    {
        lock (_sessionsGate)
        {
            if (_sessions.Remove(deviceName, out var session))
            {
                session.Dispose();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_sessionsGate)
        {
            foreach (var session in _sessions.Values)
            {
                session.Dispose();
            }

            _sessions.Clear();
        }
    }

    private sealed class CaptureSession : IDisposable
    {
        private readonly ID3D11Device _device;
        private readonly ID3D11DeviceContext _context;
        private readonly IDXGIOutputDuplication _duplication;
        private readonly ID3D11Texture2D _stagingTexture;
        private readonly MonitorLayout _monitor;
        private readonly int _width;
        private readonly int _height;
        private CapturedFrame? _lastFrame;
        private bool _disposed;

        private CaptureSession(
            MonitorLayout monitor,
            ID3D11Device device,
            ID3D11DeviceContext context,
            IDXGIOutputDuplication duplication,
            ID3D11Texture2D stagingTexture,
            int width,
            int height)
        {
            _monitor = monitor;
            _device = device;
            _context = context;
            _duplication = duplication;
            _stagingTexture = stagingTexture;
            _width = width;
            _height = height;
        }

        public bool Matches(MonitorLayout monitor) =>
            _monitor.Bounds == monitor.Bounds
            && _monitor.DeviceName.Equals(monitor.DeviceName, StringComparison.OrdinalIgnoreCase);

        public static CaptureSession Create(MonitorLayout monitor)
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            for (var adapterIndex = 0u; ; adapterIndex++)
            {
                var adapterResult = factory.EnumAdapters1(adapterIndex, out var adapter);
                if (adapterResult.Failure)
                {
                    if (adapterResult.Code == DxgiResultCode.NotFound)
                    {
                        break;
                    }

                    adapterResult.CheckError();
                }

                using (adapter)
                {
                    for (var outputIndex = 0u; ; outputIndex++)
                    {
                        var outputResult = adapter.EnumOutputs(outputIndex, out var output);
                        if (outputResult.Failure)
                        {
                            if (outputResult.Code == DxgiResultCode.NotFound)
                            {
                                break;
                            }

                            outputResult.CheckError();
                        }

                        using (output)
                        {
                            var description = output.Description;
                            var coordinates = description.DesktopCoordinates;
                            var boundsMatch = coordinates.Left == monitor.Bounds.X
                                && coordinates.Top == monitor.Bounds.Y
                                && coordinates.Right == monitor.Bounds.Right
                                && coordinates.Bottom == monitor.Bounds.Bottom;
                            var nameMatch = !string.IsNullOrWhiteSpace(description.DeviceName)
                                && string.Equals(
                                    description.DeviceName.TrimEnd('\0'),
                                    monitor.DeviceName,
                                    StringComparison.OrdinalIgnoreCase);

                            if (!boundsMatch && !nameMatch)
                            {
                                continue;
                            }

                            return CreateForOutput(monitor, adapter, output);
                        }
                    }
                }
            }

            throw new InvalidOperationException($"No DXGI output matched monitor '{monitor.DeviceName}'.");
        }

        private static CaptureSession CreateForOutput(
            MonitorLayout monitor,
            IDXGIAdapter1 adapter,
            IDXGIOutput output)
        {
            var featureLevels = new[] { FeatureLevel.Level_11_0 };
            var deviceResult = D3D11.D3D11CreateDevice(
                adapter,
                DriverType.Unknown,
                DeviceCreationFlags.BgraSupport,
                featureLevels,
                out ID3D11Device device,
                out ID3D11DeviceContext context);
            deviceResult.CheckError();

            try
            {
                using var output1 = output.QueryInterface<IDXGIOutput1>();
                var duplication = output1.DuplicateOutput(device);
                try
                {
                    var description = duplication.Description;
                    if (description.ModeDescription.Format != Format.B8G8R8A8_UNorm)
                    {
                        throw new NotSupportedException(
                            $"Desktop format {description.ModeDescription.Format} is not supported yet.");
                    }

                    var width = (int)description.ModeDescription.Width;
                    var height = (int)description.ModeDescription.Height;
                    if (width <= 0 || height <= 0)
                    {
                        throw new InvalidOperationException("DXGI reported an empty desktop image.");
                    }

                    var textureDescription = new Texture2DDescription
                    {
                        Width = (uint)width,
                        Height = (uint)height,
                        MipLevels = 1,
                        ArraySize = 1,
                        Format = description.ModeDescription.Format,
                        SampleDescription = new SampleDescription(1, 0),
                        Usage = ResourceUsage.Staging,
                        BindFlags = BindFlags.None,
                        CPUAccessFlags = CpuAccessFlags.Read,
                        MiscFlags = ResourceOptionFlags.None,
                    };

                    var staging = device.CreateTexture2D(textureDescription);
                    return new CaptureSession(monitor, device, context, duplication, staging, width, height);
                }
                catch
                {
                    duplication.Dispose();
                    throw;
                }
            }
            catch
            {
                context.Dispose();
                device.Dispose();
                throw;
            }
        }

        public CapturedFrame? Capture(int timeoutMilliseconds, bool includeMetadata, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();

            IDXGIResource? resource = null;
            var acquired = false;
            try
            {
                var result = _duplication.AcquireNextFrame(
                    (uint)Math.Max(1, timeoutMilliseconds),
                    out var frameInfo,
                    out resource);

                if (result.Failure)
                {
                    if (result.Code == DxgiResultCode.WaitTimeout)
                    {
                        return _lastFrame is null
                            ? null
                            : _lastFrame with
                            {
                                DirtyRects = [],
                                MoveRects = [],
                                CapturedAt = DateTimeOffset.UtcNow,
                            };
                    }

                    result.CheckError();
                }

                acquired = true;
                using var texture = resource.QueryInterface<ID3D11Texture2D>();
                _context.CopyResource(_stagingTexture, texture);

                var dirtyRects = includeMetadata && frameInfo.TotalMetadataBufferSize > 0
                    ? GetDirtyRects()
                    : [];
                var moveRects = includeMetadata && frameInfo.TotalMetadataBufferSize > 0
                    ? GetMoveRects()
                    : [];

                var rowBytes = _width * 4;
                var pixels = new byte[rowBytes * _height];
                var mapped = _context.Map(
                    _stagingTexture,
                    0,
                    MapMode.Read,
                    Vortice.Direct3D11.MapFlags.None);

                if (mapped.DataPointer == IntPtr.Zero)
                {
                    throw new InvalidOperationException("Mapping the staging texture returned no data.");
                }

                try
                {
                    for (var row = 0; row < _height; row++)
                    {
                        Marshal.Copy(
                            IntPtr.Add(mapped.DataPointer, row * (int)mapped.RowPitch),
                            pixels,
                            row * rowBytes,
                            rowBytes);
                    }
                }
                finally
                {
                    _context.Unmap(_stagingTexture, 0);
                }

                var frame = new CapturedFrame(
                    _monitor,
                    _width,
                    _height,
                    rowBytes,
                    pixels,
                    dirtyRects,
                    moveRects,
                    frameInfo.ProtectedContentMaskedOut,
                    UsedFallback: false,
                    CapturedAt: DateTimeOffset.UtcNow);
                _lastFrame = frame;
                return frame;
            }
            finally
            {
                if (acquired)
                {
                    _duplication.ReleaseFrame();
                }

                resource?.Dispose();
            }
        }

        private IReadOnlyList<ScreenRect> GetDirtyRects()
        {
            var capacity = 64;
            while (true)
            {
                var buffer = new RawRect[capacity];
                var bufferSize = (uint)(buffer.Length * Marshal.SizeOf<RawRect>());
                var result = _duplication.GetFrameDirtyRects(bufferSize, buffer, out var requiredSize);
                if (result.Code == DxgiResultCode.MoreData && requiredSize > bufferSize)
                {
                    capacity = (int)((requiredSize / (uint)Marshal.SizeOf<RawRect>()) + 1);
                    continue;
                }

                if (result.Failure)
                {
                    return [];
                }

                var count = (int)(requiredSize / (uint)Marshal.SizeOf<RawRect>());
                return buffer
                    .Take(Math.Min(count, buffer.Length))
                    .Select(rect => new ScreenRect(
                        rect.Left,
                        rect.Top,
                        Math.Max(0, rect.Right - rect.Left),
                        Math.Max(0, rect.Bottom - rect.Top)))
                    .ToArray();
            }
        }

        private IReadOnlyList<MoveRect> GetMoveRects()
        {
            var capacity = 32;
            while (true)
            {
                var buffer = new OutduplMoveRect[capacity];
                var bufferSize = (uint)(buffer.Length * Marshal.SizeOf<OutduplMoveRect>());
                var result = _duplication.GetFrameMoveRects(bufferSize, buffer, out var requiredSize);
                if (result.Code == DxgiResultCode.MoreData && requiredSize > bufferSize)
                {
                    capacity = (int)((requiredSize / (uint)Marshal.SizeOf<OutduplMoveRect>()) + 1);
                    continue;
                }

                if (result.Failure)
                {
                    return [];
                }

                var count = (int)(requiredSize / (uint)Marshal.SizeOf<OutduplMoveRect>());
                return buffer
                    .Take(Math.Min(count, buffer.Length))
                    .Select(rect => new MoveRect(
                        new ScreenPoint(rect.SourcePoint.X, rect.SourcePoint.Y),
                        new ScreenRect(
                            rect.DestinationRect.Left,
                            rect.DestinationRect.Top,
                            Math.Max(0, rect.DestinationRect.Right - rect.DestinationRect.Left),
                            Math.Max(0, rect.DestinationRect.Bottom - rect.DestinationRect.Top))))
                    .ToArray();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stagingTexture.Dispose();
            _duplication.Dispose();
            _context.Dispose();
            _device.Dispose();
        }
    }
}
