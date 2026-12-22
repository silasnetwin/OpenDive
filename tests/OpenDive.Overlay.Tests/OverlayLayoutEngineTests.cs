using OpenDive.Core.Display;
using OpenDive.Overlay;

namespace OpenDive.Overlay.Tests;

public sealed class OverlayLayoutEngineTests
{
    [Fact]
    public void Project_AtHundredPercent_KeepsScreenCoordinates()
    {
        var monitor = Monitor("primary", new ScreenRect(0, 0, 1920, 1080), 96);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.TargetFrame,
            Bounds = new ScreenRect(100, 120, 300, 50),
        });

        var frame = new OverlayLayoutEngine().Project(scene, monitor);

        var annotation = Assert.Single(frame.Annotations);
        Assert.Equal(new OverlayRect(100, 120, 300, 50), annotation.Bounds);
    }

    [Fact]
    public void Project_AtHundredFiftyPercent_ConvertsToDips()
    {
        var monitor = Monitor("primary", new ScreenRect(0, 0, 2560, 1440), 144);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.TargetFrame,
            Bounds = new ScreenRect(144, 144, 288, 144),
        });

        var frame = new OverlayLayoutEngine().Project(scene, monitor);

        var bounds = Assert.Single(frame.Annotations).Bounds;
        Assert.NotNull(bounds);
        Assert.Equal(96, bounds.Value.X, 3);
        Assert.Equal(96, bounds.Value.Y, 3);
        Assert.Equal(192, bounds.Value.Width, 3);
        Assert.Equal(96, bounds.Value.Height, 3);
    }

    [Fact]
    public void Project_HandlesNegativeMonitorOrigin()
    {
        var monitor = Monitor("left", new ScreenRect(-1920, 0, 1920, 1080), 120);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.TargetFrame,
            Bounds = new ScreenRect(-1800, 100, 240, 120),
        });

        var frame = new OverlayLayoutEngine().Project(scene, monitor);

        var bounds = Assert.Single(frame.Annotations).Bounds;
        Assert.NotNull(bounds);
        Assert.Equal(96, bounds.Value.X, 3);
        Assert.Equal(80, bounds.Value.Y, 3);
        Assert.Equal(192, bounds.Value.Width, 3);
        Assert.Equal(96, bounds.Value.Height, 3);
    }

    [Fact]
    public void Project_FiltersAnnotationsFromOtherMonitors()
    {
        var left = Monitor("left", new ScreenRect(-1920, 0, 1920, 1080), 96);
        var right = Monitor("right", new ScreenRect(0, 0, 1920, 1080), 96);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.TargetFrame,
            Bounds = new ScreenRect(100, 100, 200, 100),
        });

        var onRight = new OverlayLayoutEngine().Project(scene, right);
        var onLeft = new OverlayLayoutEngine().Project(scene, left);

        Assert.Single(onRight.Annotations);
        Assert.Empty(onLeft.Annotations);
    }

    [Fact]
    public void Project_IncludesSinglePointAnnotations()
    {
        var monitor = Monitor("primary", new ScreenRect(0, 0, 1920, 1080), 96);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.ClickRipple,
            Start = new ScreenPoint(500, 400),
        });

        var frame = new OverlayLayoutEngine().Project(scene, monitor);

        Assert.Single(frame.Annotations);
    }

    [Fact]
    public void Project_IncludesArrowWhenBoundingBoxTouchesMonitor()
    {
        var monitor = Monitor("primary", new ScreenRect(0, 0, 1920, 1080), 96);
        var scene = Scene(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.Arrow,
            Start = new ScreenPoint(100, 100),
            End = new ScreenPoint(800, 600),
        });

        var frame = new OverlayLayoutEngine().Project(scene, monitor);

        Assert.Single(frame.Annotations);
    }

    private static MonitorLayout Monitor(string name, ScreenRect bounds, uint dpi) =>
        new(name, bounds, bounds, dpi, IsPrimary: name == "primary");

    private static OverlayScene Scene(params OverlayAnnotation[] annotations) =>
        new(
            OverlaySceneKind.Preview,
            "Test",
            "Test",
            annotations,
            DateTimeOffset.UtcNow);
}
