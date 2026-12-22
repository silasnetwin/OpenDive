using OpenDive.Core.Display;
using OpenDive.Perception.Capture;

namespace OpenDive.Perception.Tests;

public sealed class DirtyRectMergerTests
{
    [Fact]
    public void Merge_NullOrEmpty_ReturnsEmpty() =>
        Assert.Empty(DirtyRectMerger.Merge(null));

    [Fact]
    public void Merge_DropsEmptyRectangles()
    {
        var merged = DirtyRectMerger.Merge(
        [
            new ScreenRect(0, 0, 0, 10),
            new ScreenRect(0, 0, 10, 10),
        ]);

        Assert.Single(merged);
        Assert.Equal(new ScreenRect(0, 0, 10, 10), merged[0]);
    }

    [Fact]
    public void Merge_CombinesOverlappingAndTouchingRectangles()
    {
        var merged = DirtyRectMerger.Merge(
        [
            new ScreenRect(0, 0, 10, 10),
            new ScreenRect(5, 5, 10, 10),
            new ScreenRect(15, 0, 5, 5),
        ]);

        Assert.Single(merged);
        Assert.Equal(new ScreenRect(0, 0, 20, 15), merged[0]);
    }

    [Fact]
    public void Merge_KeepsDistantRectanglesSeparate()
    {
        var merged = DirtyRectMerger.Merge(
        [
            new ScreenRect(0, 0, 10, 10),
            new ScreenRect(100, 100, 10, 10),
        ]);

        Assert.Equal(2, merged.Count);
    }

    [Fact]
    public void Merge_CapsToBoundingBoxWhenLimitIsExceeded()
    {
        var merged = DirtyRectMerger.Merge(
        [
            new ScreenRect(0, 0, 10, 10),
            new ScreenRect(100, 100, 10, 10),
            new ScreenRect(200, 200, 10, 10),
        ],
        maxRectangles: 2);

        Assert.Single(merged);
        Assert.Equal(new ScreenRect(0, 0, 210, 210), merged[0]);
    }

    [Fact]
    public void Merge_RejectsNonPositiveLimit() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DirtyRectMerger.Merge([], 0));
}
