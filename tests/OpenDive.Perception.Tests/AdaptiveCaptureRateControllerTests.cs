using OpenDive.Perception.Capture;

namespace OpenDive.Perception.Tests;

public sealed class AdaptiveCaptureRateControllerTests
{
    [Fact]
    public void Observe_WithoutChange_BacksOff()
    {
        var controller = new AdaptiveCaptureRateController(
            TimeSpan.FromMilliseconds(20),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(20));
        var initial = controller.CurrentInterval;

        var interval = controller.Observe(hasRelevantChange: false, agentIsActing: false);

        Assert.True(interval > initial);
        Assert.True(interval <= TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void Observe_WithChangeOrAction_SnapsToMinimum()
    {
        var controller = new AdaptiveCaptureRateController(
            TimeSpan.FromMilliseconds(20),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(20));
        controller.Observe(false, false);
        controller.Observe(false, false);

        Assert.Equal(TimeSpan.FromMilliseconds(20), controller.Observe(true, false));
        controller.Observe(false, false);
        Assert.Equal(TimeSpan.FromMilliseconds(20), controller.Observe(false, true));
    }

    [Fact]
    public void Observe_NeverExceedsMaximum()
    {
        var controller = new AdaptiveCaptureRateController(
            TimeSpan.FromMilliseconds(10),
            TimeSpan.FromMilliseconds(30),
            TimeSpan.FromMilliseconds(10));
        var interval = TimeSpan.Zero;
        for (var index = 0; index < 20; index++)
        {
            interval = controller.Observe(false, false);
        }

        Assert.Equal(TimeSpan.FromMilliseconds(30), interval);
    }

    [Fact]
    public void Reset_ReturnsToMinimum()
    {
        var controller = new AdaptiveCaptureRateController(
            TimeSpan.FromMilliseconds(10),
            TimeSpan.FromMilliseconds(30),
            TimeSpan.FromMilliseconds(10));
        controller.Observe(false, false);

        controller.Reset();

        Assert.Equal(TimeSpan.FromMilliseconds(10), controller.CurrentInterval);
    }

    [Theory]
    [InlineData(0, 100, 10)]
    [InlineData(20, 10, 10)]
    [InlineData(10, 30, 0)]
    public void Constructor_RejectsInvalidRanges(int minimum, int maximum, int step)
    {
        Assert.ThrowsAny<ArgumentOutOfRangeException>(() => new AdaptiveCaptureRateController(
            TimeSpan.FromMilliseconds(minimum),
            TimeSpan.FromMilliseconds(maximum),
            TimeSpan.FromMilliseconds(step)));
    }
}
