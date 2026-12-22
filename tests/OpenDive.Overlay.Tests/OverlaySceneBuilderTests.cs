using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Overlay;

namespace OpenDive.Overlay.Tests;

public sealed class OverlaySceneBuilderTests
{
    private static readonly MonitorLayout Monitor = new(
        "primary",
        new ScreenRect(0, 0, 1920, 1080),
        new ScreenRect(0, 0, 1920, 1040),
        96,
        true);

    private static readonly MonitorLayout[] Monitors = [Monitor];
    private static readonly OverlaySceneBuilder Builder = new();

    [Fact]
    public void BuildDryRunPreview_ShowsAllPlannedTargetsAndActiveStep()
    {
        var sequence = OverlayDemoScenarios.CreateSequence(Monitor, CompanionMode.DryRun);

        var scene = Builder.BuildDryRunPreview(sequence, 1, Monitors);

        Assert.Equal(OverlaySceneKind.Preview, scene.Kind);
        Assert.Equal(3, scene.Annotations.Count(annotation => annotation.Kind == OverlayAnnotationKind.TargetFrame));
        Assert.Equal(3, scene.Annotations.Count(annotation => annotation.Kind == OverlayAnnotationKind.StepBadge));
        Assert.Equal(2, scene.Annotations.Count(annotation => annotation.Kind == OverlayAnnotationKind.Arrow));
        Assert.Single(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.Dim);
        var active = scene.Annotations.First(annotation =>
            annotation.Kind == OverlayAnnotationKind.TargetFrame && annotation.IsActive);
        Assert.Equal(OverlayTone.Accent, active.Tone);
        var instruction = scene.Annotations.Single(annotation => annotation.Kind == OverlayAnnotationKind.InstructionCard);
        Assert.Contains("Passwortfeld", instruction.Text);
        Assert.Equal(2, instruction.StepNumber);
    }

    [Fact]
    public void BuildGuideStep_ShowsProgressArrowAndUserHint()
    {
        var sequence = OverlayDemoScenarios.CreateSequence(Monitor, CompanionMode.Guide);

        var scene = Builder.BuildGuideStep(sequence, 1, Monitors);

        Assert.Equal(OverlaySceneKind.Guide, scene.Kind);
        var instruction = scene.Annotations.Single(annotation => annotation.Kind == OverlayAnnotationKind.InstructionCard);
        Assert.Equal(2, instruction.StepNumber);
        Assert.Equal(3, instruction.StepCount);
        Assert.Equal(2 / 3.0, instruction.Progress, 3);
        Assert.Single(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.TargetFrame);
        Assert.Single(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.Arrow);
        Assert.Contains(
            scene.Annotations,
            annotation => annotation.Kind == OverlayAnnotationKind.Label
                && annotation.Text?.Contains("visuell", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void BuildActionStatus_IncludesRippleWhenRequested()
    {
        var sequence = OverlayDemoScenarios.CreateSequence(Monitor, CompanionMode.Drive);

        var scene = Builder.BuildActionStatus(
            sequence,
            1,
            target: null,
            "Ziel wird angefahren",
            Monitors,
            showRipple: true);

        Assert.Contains(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.ClickRipple);
        Assert.Contains(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.TargetFrame);
        Assert.Contains(scene.Annotations, annotation => annotation.Kind == OverlayAnnotationKind.Arrow);
    }

    [Fact]
    public void BuildDryRunPreview_ClampsActiveIndex()
    {
        var sequence = OverlayDemoScenarios.CreateSequence(Monitor, CompanionMode.DryRun);

        var scene = Builder.BuildDryRunPreview(sequence, 99, Monitors);

        var instruction = scene.Annotations.Single(annotation => annotation.Kind == OverlayAnnotationKind.InstructionCard);
        Assert.Equal(3, instruction.StepNumber);
    }
}
