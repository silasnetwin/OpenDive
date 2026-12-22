using OpenDive.Core.Display;

namespace OpenDive.Overlay;

public readonly record struct OverlayPoint(double X, double Y);

public readonly record struct OverlayRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public bool Intersects(OverlayRect other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;

    public OverlayRect Inflate(double amount) =>
        new(X - amount, Y - amount, Width + (2 * amount), Height + (2 * amount));

    public OverlayRect ClampInside(OverlayRect container)
    {
        var x = Math.Max(container.X, Math.Min(X, container.Right - Width));
        var y = Math.Max(container.Y, Math.Min(Y, container.Bottom - Height));
        return this with { X = x, Y = y };
    }
}

public sealed record ProjectedOverlayAnnotation(
    OverlayAnnotationKind Kind,
    OverlayRect? Bounds,
    OverlayPoint? Start,
    OverlayPoint? End,
    string? Text,
    string? SecondaryText,
    int? StepNumber,
    int? StepCount,
    OverlayTone Tone,
    bool IsActive,
    bool IsAnimated,
    double Opacity,
    double Progress);

public sealed record MonitorOverlayFrame(
    MonitorLayout Monitor,
    double WidthDip,
    double HeightDip,
    IReadOnlyList<ProjectedOverlayAnnotation> Annotations)
{
    public bool HasAnimation => Annotations.Any(annotation => annotation.IsAnimated);
}

/// <summary>
/// Converts a physical-pixel scene into per-monitor DIP coordinates and clips
/// annotations to the monitors they actually touch.
/// </summary>
public sealed class OverlayLayoutEngine
{
    private const double ArrowPaddingDip = 48;

    public MonitorOverlayFrame Project(OverlayScene scene, MonitorLayout monitor)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(monitor);

        var scale = Math.Max(0.5, monitor.Dpi / 96.0);
        var monitorRectDip = new OverlayRect(
            0,
            0,
            monitor.Bounds.Width / scale,
            monitor.Bounds.Height / scale);
        var annotations = new List<ProjectedOverlayAnnotation>();

        foreach (var annotation in scene.Annotations)
        {
            var bounds = annotation.Bounds is { } physicalBounds
                ? ToLocal(physicalBounds, monitor, scale)
                : (OverlayRect?)null;
            var start = annotation.Start is { } physicalStart
                ? ToLocal(physicalStart, monitor, scale)
                : (OverlayPoint?)null;
            var end = annotation.End is { } physicalEnd
                ? ToLocal(physicalEnd, monitor, scale)
                : (OverlayPoint?)null;

            if (!TouchesMonitor(bounds, start, end, monitorRectDip))
            {
                continue;
            }

            annotations.Add(new ProjectedOverlayAnnotation(
                annotation.Kind,
                bounds,
                start,
                end,
                annotation.Text,
                annotation.SecondaryText,
                annotation.StepNumber,
                annotation.StepCount,
                annotation.Tone,
                annotation.IsActive,
                annotation.IsAnimated,
                annotation.Opacity,
                annotation.Progress));
        }

        return new MonitorOverlayFrame(monitor, monitorRectDip.Width, monitorRectDip.Height, annotations);
    }

    private static bool TouchesMonitor(
        OverlayRect? bounds,
        OverlayPoint? start,
        OverlayPoint? end,
        OverlayRect monitor)
    {
        var testRect = bounds;
        if (testRect is null && start is { } from && end is { } to)
        {
            testRect = new OverlayRect(
                Math.Min(from.X, to.X),
                Math.Min(from.Y, to.Y),
                Math.Abs(from.X - to.X),
                Math.Abs(from.Y - to.Y));
        }
        else if (testRect is null && start is { } point)
        {
            testRect = new OverlayRect(point.X, point.Y, 1, 1);
        }

        return testRect is { } rect && rect.Inflate(ArrowPaddingDip).Intersects(monitor);
    }

    private static OverlayRect ToLocal(ScreenRect rect, MonitorLayout monitor, double scale) =>
        new(
            (rect.X - monitor.Bounds.X) / scale,
            (rect.Y - monitor.Bounds.Y) / scale,
            rect.Width / scale,
            rect.Height / scale);

    private static OverlayPoint ToLocal(ScreenPoint point, MonitorLayout monitor, double scale) =>
        new(
            (point.X - monitor.Bounds.X) / scale,
            (point.Y - monitor.Bounds.Y) / scale);
}
