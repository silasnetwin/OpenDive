using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.UiAutomation;

namespace OpenDive.Perception.Tests;

public sealed class TargetResolverTests
{
    [Fact]
    public void Resolve_ExactRuntimeIdAndBounds_IsFresh()
    {
        var element = Element("1.2", "SaveButton", "Save", new ScreenRect(10, 10, 50, 20));

        var resolution = TargetResolver.Resolve(Tracked(element), Tree(element));

        Assert.Equal(TargetFreshness.Fresh, resolution.Status);
        Assert.True(resolution.IsUsable);
        Assert.Equal(element.Bounds, resolution.Bounds);
    }

    [Fact]
    public void Resolve_ExactRuntimeIdMoved_IsMoved()
    {
        var element = Element("1.2", "SaveButton", "Save", new ScreenRect(200, 100, 50, 20));
        var target = new TrackedTarget(
            element.RuntimeId,
            element.AutomationId,
            element.Name,
            element.ControlType,
            new ScreenRect(10, 10, 50, 20));

        var resolution = TargetResolver.Resolve(target, Tree(element));

        Assert.Equal(TargetFreshness.Moved, resolution.Status);
        Assert.Equal(element.Bounds, resolution.Bounds);
    }

    [Fact]
    public void Resolve_Missing_IsReported()
    {
        var target = Tracked(Element("1.2", "SaveButton", "Save", new ScreenRect(10, 10, 50, 20)));
        var other = Element("9.9", "Other", "Other", new ScreenRect(10, 10, 50, 20));

        var resolution = TargetResolver.Resolve(target, Tree(other));

        Assert.Equal(TargetFreshness.Missing, resolution.Status);
        Assert.False(resolution.IsUsable);
    }

    [Fact]
    public void Resolve_EqualCandidates_IsAmbiguous()
    {
        var target = new TrackedTarget(null, "SaveButton", "Save", "Button", new ScreenRect(10, 10, 50, 20));
        var first = Element(null, "SaveButton", "Save", new ScreenRect(10, 10, 50, 20));
        var second = Element(null, "SaveButton", "Save", new ScreenRect(10, 10, 50, 20));

        var resolution = TargetResolver.Resolve(target, Tree(first, second));

        Assert.Equal(TargetFreshness.Ambiguous, resolution.Status);
    }

    [Fact]
    public void Resolve_FarCandidateWithoutRuntimeId_IsAmbiguous()
    {
        var target = new TrackedTarget(null, "SaveButton", "Save", "Button", new ScreenRect(0, 0, 10, 10));
        var far = Element(null, "SaveButton", "Save", new ScreenRect(1000, 1000, 10, 10));

        var resolution = TargetResolver.Resolve(target, Tree(far), maximumDistancePx: 120);

        Assert.Equal(TargetFreshness.Ambiguous, resolution.Status);
    }

    [Fact]
    public void Resolve_ValidatesArguments()
    {
        var target = new TrackedTarget(null, null, null, "Button", new ScreenRect(0, 0, 10, 10));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TargetResolver.Resolve(target, Tree(), maximumDistancePx: -1));
    }

    private static UiElementSnapshot Element(
        string? runtimeId,
        string? automationId,
        string? name,
        ScreenRect bounds) =>
        new(
            "e0001",
            null,
            0,
            "Button",
            name,
            automationId,
            bounds,
            IsEnabled: true,
            IsOffscreen: false,
            IsPassword: false,
            Value: null,
            [],
            42,
            0,
            runtimeId);

    private static UiTreeSnapshot Tree(params UiElementSnapshot[] elements) =>
        new(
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

    private static TrackedTarget Tracked(UiElementSnapshot element) =>
        TrackedTarget.FromElement(element);
}
