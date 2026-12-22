using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.Capture;

namespace OpenDive.Perception.Tests;

public sealed class FrameBrokerTests
{
    [Fact]
    public void Publish_KeepsOnlyNewestFramePerMonitor()
    {
        var broker = new FrameBroker();
        var first = CreateFrame("display-1", sequenceByte: 1);
        var second = CreateFrame("display-1", sequenceByte: 2);

        broker.Publish(first);
        broker.Publish(second);

        Assert.Same(second, broker.GetLatest("display-1"));
        Assert.Equal(2, broker.PublishedCount);
        Assert.Single(broker.GetAll());
    }

    [Fact]
    public void Publish_TracksMultipleMonitors()
    {
        var broker = new FrameBroker();
        broker.Publish(CreateFrame("display-1", 1));
        broker.Publish(CreateFrame("display-2", 2));

        Assert.Equal(2, broker.GetAll().Count);

        broker.Clear();
        Assert.Empty(broker.GetAll());
    }

    [Fact]
    public void GetLatest_IsCaseInsensitiveAndValidatesName()
    {
        var broker = new FrameBroker();
        broker.Publish(CreateFrame(@"\\.\DISPLAY1", 1));

        Assert.NotNull(broker.GetLatest(@"\\.\display1"));
        Assert.Throws<ArgumentException>(() => broker.GetLatest(" "));
    }

    private static CapturedFrame CreateFrame(string deviceName, byte sequenceByte) =>
        new(
            new MonitorLayout(deviceName, new ScreenRect(0, 0, 10, 10), new ScreenRect(0, 0, 10, 10), 96, true),
            1,
            1,
            4,
            [sequenceByte, 0, 0, 255],
            [],
            [],
            IsProtectedContent: false,
            UsedFallback: false,
            CapturedAt: DateTimeOffset.UtcNow);
}
