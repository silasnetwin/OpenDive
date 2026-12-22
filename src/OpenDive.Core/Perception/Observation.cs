using OpenDive.Core.Display;

namespace OpenDive.Core.Perception;

public enum ObservationImageFormat
{
    Png,
    Jpeg,
}

public sealed record EncodedImage(
    string MediaType,
    int Width,
    int Height,
    byte[] Data);

public sealed record MonitorObservation(
    MonitorLayout Monitor,
    EncodedImage Image,
    IReadOnlyList<ScreenRect> DirtyRects);

public sealed record ObservationOptions
{
    public bool IncludeAllMonitors { get; init; } = true;

    public int MaxImageDimension { get; init; } = 1280;

    public ObservationImageFormat ImageFormat { get; init; } = ObservationImageFormat.Jpeg;

    public int JpegQuality { get; init; } = 80;

    public UiCaptureOptions Ui { get; init; } = new();
}

public sealed record ScreenObservation(
    DateTimeOffset CapturedAt,
    UiTreeSnapshot Ui,
    IReadOnlyList<MonitorObservation> Monitors,
    ScreenPoint Cursor,
    bool IsDegraded,
    IReadOnlyList<string> Warnings);

public interface IObservationService
{
    Task<ScreenObservation> CaptureAsync(ObservationOptions options, CancellationToken cancellationToken = default);
}
