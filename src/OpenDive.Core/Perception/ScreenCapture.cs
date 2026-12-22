using OpenDive.Core.Display;

namespace OpenDive.Core.Perception;

public sealed record ScreenCaptureOptions
{
    public int TimeoutMilliseconds { get; init; } = 100;

    public bool IncludeDirtyRects { get; init; } = true;
}

public sealed record MoveRect(ScreenPoint SourcePoint, ScreenRect DestinationRect);

public sealed record CapturedFrame(
    MonitorLayout Monitor,
    int Width,
    int Height,
    int Stride,
    byte[] Pixels,
    IReadOnlyList<ScreenRect> DirtyRects,
    IReadOnlyList<MoveRect> MoveRects,
    bool IsProtectedContent,
    bool UsedFallback,
    DateTimeOffset CapturedAt);

public sealed record ScreenCaptureResult(
    IReadOnlyList<CapturedFrame> Frames,
    IReadOnlyList<string> Warnings);

public interface IScreenCaptureService : IDisposable
{
    ScreenCaptureResult Capture(ScreenCaptureOptions options, CancellationToken cancellationToken = default);
}
