using System.Diagnostics;
using OpenDive.Automation.Input;

namespace OpenDive.Automation.Tests;

public sealed class DoubleEscapeDetectorTests
{
    [Fact]
    public void Register_TriggersOnceForTwoPressesInsideWindow()
    {
        var detector = new DoubleEscapeDetector(TimeSpan.FromMilliseconds(600));
        var start = Stopwatch.GetTimestamp();
        var halfWindow = (long)(detector.Window.TotalSeconds * Stopwatch.Frequency / 2);

        Assert.False(detector.Register(start));
        Assert.True(detector.Register(start + halfWindow));
        Assert.False(detector.Register(start + halfWindow + halfWindow));
    }

    [Fact]
    public void Register_DoesNotTriggerOutsideWindow()
    {
        var detector = new DoubleEscapeDetector(TimeSpan.FromMilliseconds(100));
        var start = Stopwatch.GetTimestamp();
        var tooLate = start + (long)(detector.Window.TotalSeconds * Stopwatch.Frequency) + Stopwatch.Frequency;

        Assert.False(detector.Register(start));
        Assert.False(detector.Register(tooLate));
    }

    [Fact]
    public void Reset_ClearsPendingPress()
    {
        var detector = new DoubleEscapeDetector(TimeSpan.FromSeconds(1));
        var start = Stopwatch.GetTimestamp();

        Assert.False(detector.Register(start));
        detector.Reset();
        Assert.False(detector.Register(start + 1));
    }

    [Fact]
    public void Constructor_RejectsNonPositiveWindow() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DoubleEscapeDetector(TimeSpan.Zero));
}
