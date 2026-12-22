using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.Observation;

namespace OpenDive.Perception.Tests;

public sealed class ObservationChangeTrackerTests
{
    [Fact]
    public void Update_FirstObservationIsRelevant()
    {
        var tracker = new ObservationChangeTracker();

        var delta = tracker.Update(CreateObservation("a", imageByte: 1));

        Assert.True(delta.HasRelevantChange);
        Assert.True(delta.ShouldSendImage);
        Assert.True(delta.UiTreeChanged);
        Assert.True(delta.ForegroundWindowChanged);
    }

    [Fact]
    public void Update_IdenticalObservationIsSuppressed()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1));

        var delta = tracker.Update(CreateObservation("a", 1));

        Assert.False(delta.HasRelevantChange);
        Assert.False(delta.ShouldSendImage);
        Assert.False(delta.UiTreeChanged);
        Assert.False(delta.ForegroundWindowChanged);
    }

    [Fact]
    public void Update_UiValueChangeReportsElement()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1));

        var delta = tracker.Update(CreateObservation("b", 1));

        Assert.True(delta.UiTreeChanged);
        Assert.Contains("e0001", delta.ChangedElementIds);
        Assert.False(delta.ShouldSendImage);
    }

    [Fact]
    public void Update_RemovedElementIsReported()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1, includeElement: true));

        var delta = tracker.Update(CreateObservation("a", 1, includeElement: false));

        Assert.True(delta.UiTreeChanged);
        Assert.Contains("1.2", delta.RemovedElementKeys);
    }

    [Fact]
    public void Update_ImageChangeRequestsScreenshot()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1));

        var delta = tracker.Update(CreateObservation("a", 2));

        Assert.True(delta.ShouldSendImage);
        Assert.Contains("display", delta.ChangedMonitorDeviceNames);
        Assert.NotEmpty(delta.RelevantDirtyRects);
    }

    [Fact]
    public void Update_TitleChangeReportsForegroundChange()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1));

        var delta = tracker.Update(CreateObservation("a", 1) with
        {
            Ui = CreateObservation("a", 1).Ui with { WindowTitle = "Other" },
        });

        Assert.True(delta.ForegroundWindowChanged);
    }

    [Fact]
    public void Reset_ForgetsPreviousSnapshot()
    {
        var tracker = new ObservationChangeTracker();
        tracker.Update(CreateObservation("a", 1));
        tracker.Reset();

        var delta = tracker.Update(CreateObservation("a", 1));

        Assert.True(delta.HasRelevantChange);
    }

    private static ScreenObservation CreateObservation(
        string value,
        byte imageByte,
        bool includeElement = true)
    {
        var elements = includeElement
            ? new[]
            {
                new UiElementSnapshot(
                    "e0001",
                    null,
                    0,
                    "Button",
                    "Save",
                    "SaveButton",
                    new ScreenRect(10, 20, 30, 20),
                    IsEnabled: true,
                    IsOffscreen: false,
                    IsPassword: false,
                    value,
                    [],
                    42,
                    0,
                    "1.2"),
            }
            : [];
        var tree = new UiTreeSnapshot(
            DateTimeOffset.UtcNow,
            "Window",
            42,
            "test",
            100,
            100,
            elements,
            Truncated: false,
            TimedOut: false,
            HadErrors: false,
            TimeSpan.Zero);
        var monitor = new MonitorLayout(
            "display",
            new ScreenRect(0, 0, 100, 100),
            new ScreenRect(0, 0, 100, 100),
            96,
            true);
        return new ScreenObservation(
            DateTimeOffset.UtcNow,
            tree,
            [new MonitorObservation(
                monitor,
                new EncodedImage("image/png", 10, 10, [imageByte]),
                [new ScreenRect(0, 0, 10, 10)])],
            new ScreenPoint(0, 0),
            IsDegraded: false,
            []);
    }
}
