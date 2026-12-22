using OpenDive.Automation.Input;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Automation.Tests;

public sealed class MousePathGeneratorTests
{
    [Fact]
    public void Generate_EndsExactlyAtTarget()
    {
        var path = MousePathGenerator.Generate(
            new ScreenPoint(10, 10),
            new ScreenPoint(400, 250),
            new MousePathOptions(InputSpeedProfile.Balanced, Humanize: true, Seed: 7));

        Assert.NotEmpty(path.Points);
        Assert.Equal(new ScreenPoint(400, 250), path.Points[^1]);
        Assert.True(path.StepDelay > TimeSpan.Zero);
    }

    [Fact]
    public void Generate_IsDeterministicForSeed()
    {
        var options = new MousePathOptions(InputSpeedProfile.Balanced, Humanize: true, Seed: 42);
        var first = MousePathGenerator.Generate(new ScreenPoint(0, 0), new ScreenPoint(500, 300), options);
        var second = MousePathGenerator.Generate(new ScreenPoint(0, 0), new ScreenPoint(500, 300), options);

        Assert.Equal(first.Points, second.Points);
        Assert.Equal(first.Duration, second.Duration);
    }

    [Fact]
    public void Generate_HumanizedPathCurvesAwayFromStraightLine()
    {
        var path = MousePathGenerator.Generate(
            new ScreenPoint(0, 0),
            new ScreenPoint(600, 0),
            new MousePathOptions(InputSpeedProfile.Balanced, Humanize: true, CurveIntensity: 0.35, Seed: 123));

        Assert.Contains(path.Points, point => point.Y != 0);
    }

    [Fact]
    public void Generate_StraightPathStaysOnLine()
    {
        var path = MousePathGenerator.Generate(
            new ScreenPoint(0, 0),
            new ScreenPoint(600, 0),
            new MousePathOptions(InputSpeedProfile.Balanced, Humanize: false, Seed: 123));

        Assert.All(path.Points, point => Assert.Equal(0, point.Y));
    }

    [Fact]
    public void Generate_FastProfileIsShorterThanCautious()
    {
        var fast = MousePathGenerator.Generate(
            new ScreenPoint(0, 0),
            new ScreenPoint(500, 0),
            new MousePathOptions(InputSpeedProfile.Fast, Humanize: false));
        var cautious = MousePathGenerator.Generate(
            new ScreenPoint(0, 0),
            new ScreenPoint(500, 0),
            new MousePathOptions(InputSpeedProfile.Cautious, Humanize: false));

        Assert.True(fast.Duration < cautious.Duration);
    }

    [Fact]
    public void Generate_SamePointProducesEmptyPath() =>
        Assert.Empty(MousePathGenerator.Generate(
            new ScreenPoint(20, 20),
            new ScreenPoint(20, 20),
            new MousePathOptions(InputSpeedProfile.Balanced, Humanize: false)).Points);
}
