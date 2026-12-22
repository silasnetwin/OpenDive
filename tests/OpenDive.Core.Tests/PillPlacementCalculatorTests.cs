using OpenDive.Core.Display;

namespace OpenDive.Core.Tests;

public sealed class PillPlacementCalculatorTests
{
    private static readonly MonitorLayout Primary = new(
        "primary",
        new ScreenRect(0, 0, 1920, 1080),
        new ScreenRect(0, 0, 1920, 1040),
        96,
        true);

    private static readonly MonitorLayout Secondary = new(
        "secondary",
        new ScreenRect(-1280, 0, 1280, 1024),
        new ScreenRect(-1280, 0, 1280, 984),
        144,
        false);

    [Fact]
    public void Calculate_ThrowsWithoutMonitors() =>
        Assert.Throws<ArgumentException>(() => PillPlacementCalculator.Calculate([], new ScreenPoint(0, 0), 100, 40));

    [Fact]
    public void Calculate_ChoosesCursorMonitorAndCentersPill()
    {
        var placement = PillPlacementCalculator.Calculate(
            [Primary, Secondary],
            new ScreenPoint(-50, 100),
            560,
            96);

        Assert.Equal("secondary", placement.MonitorDeviceName);
        Assert.Equal(-1280 + ((1280 - 560) / 2), placement.Bounds.X);
        Assert.Equal(984 - 96 - PillPlacementCalculator.MarginPx, placement.Bounds.Y);
    }

    [Fact]
    public void Calculate_RespectsTaskbarWorkArea()
    {
        var placement = PillPlacementCalculator.Calculate([Primary], new ScreenPoint(10, 10), 500, 80);

        Assert.True(placement.Bounds.Bottom <= Primary.WorkArea.Bottom);
    }

    [Fact]
    public void Calculate_UsesAndClampsSavedPosition()
    {
        var placement = PillPlacementCalculator.Calculate(
            [Primary, Secondary],
            new ScreenPoint(0, 0),
            560,
            96,
            new ScreenPoint(-1000, 900));

        Assert.Equal("secondary", placement.MonitorDeviceName);
        Assert.True(placement.Bounds.Bottom <= Secondary.WorkArea.Bottom);
        Assert.True(placement.Bounds.X >= Secondary.WorkArea.X);
    }

    [Fact]
    public void Calculate_IgnoresSavedPositionOffscreen()
    {
        var placement = PillPlacementCalculator.Calculate(
            [Primary],
            new ScreenPoint(10, 10),
            560,
            96,
            new ScreenPoint(5000, 5000));

        Assert.Equal("primary", placement.MonitorDeviceName);
        Assert.Equal((1920 - 560) / 2, placement.Bounds.X);
    }

    [Fact]
    public void Calculate_FallsBackToPrimaryWhenCursorIsOutsideAllMonitors()
    {
        var placement = PillPlacementCalculator.Calculate(
            [Secondary, Primary],
            new ScreenPoint(9999, 9999),
            400,
            80);

        Assert.Equal("primary", placement.MonitorDeviceName);
    }
}
