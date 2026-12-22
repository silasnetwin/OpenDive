using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Core.Tests;

public sealed class ActionSequenceTests
{
    [Theory]
    [InlineData(CompanionMode.Drive, true, true, false)]
    [InlineData(CompanionMode.Background, false, true, false)]
    [InlineData(CompanionMode.DryRun, false, false, true)]
    [InlineData(CompanionMode.Guide, false, false, true)]
    public void CompanionMode_Capabilities(
        CompanionMode mode,
        bool physicalInput,
        bool uiAutomation,
        bool observationOnly)
    {
        Assert.Equal(physicalInput, mode.AllowsPhysicalInput());
        Assert.Equal(uiAutomation, mode.AllowsUiAutomation());
        Assert.Equal(observationOnly, mode.IsObservationOnly());
    }

    [Fact]
    public void AutomationAction_ValidatesRequiredFields()
    {
        Assert.Throws<ArgumentException>(() => new AutomationAction
        {
            Kind = AutomationActionKind.MovePointer,
        }.Validate());
        Assert.Throws<ArgumentException>(() => new AutomationAction
        {
            Kind = AutomationActionKind.Click,
        }.Validate());
        Assert.Throws<ArgumentException>(() => AutomationAction.Type(string.Empty).Validate());
        Assert.Throws<ArgumentException>(() => AutomationAction.PressKey(" ").Validate());
        Assert.Throws<ArgumentException>(() => new AutomationAction
        {
            Kind = AutomationActionKind.Scroll,
        }.Validate());
        Assert.Throws<ArgumentException>(() => new AutomationAction
        {
            Kind = AutomationActionKind.SetValue,
            Target = Target(),
        }.Validate());
        Assert.Throws<ArgumentException>(() => AutomationAction.Wait(0).Validate());
    }

    [Fact]
    public void AutomationAction_ValidFactoriesPass()
    {
        AutomationAction.Move(new ScreenPoint(1, 2)).Validate();
        AutomationAction.Click(Target()).Validate();
        AutomationAction.Type("text").Validate();
        AutomationAction.Invoke(Target()).Validate();
        AutomationAction.SetValue(Target(), "value").Validate();
        AutomationAction.Wait(10).Validate();
    }

    [Fact]
    public void ActionSequence_RequiresStepsAndUniqueIds()
    {
        Assert.Throws<ArgumentException>(() => new ActionSequence(
            "seq",
            "goal",
            CompanionMode.Drive,
            []).Validate());

        var duplicate = new ActionSequence(
            "seq",
            "goal",
            CompanionMode.Drive,
            [
                new ActionStep("same", AutomationAction.Wait(1), "one"),
                new ActionStep("same", AutomationAction.Wait(1), "two"),
            ]);
        Assert.Throws<ArgumentException>(() => duplicate.Validate());

        new ActionSequence(
            "seq",
            "goal",
            CompanionMode.Drive,
            [new ActionStep("one", AutomationAction.Wait(1), "one")]).Validate();
    }

    [Fact]
    public void TrackedTarget_FromElement_CopiesIdentityAndBounds()
    {
        var element = new UiElementSnapshot(
            "e0001",
            null,
            0,
            "Button",
            "Save",
            "SaveButton",
            new ScreenRect(1, 2, 3, 4),
            true,
            false,
            false,
            null,
            [],
            42,
            99,
            "1.2");

        var target = TrackedTarget.FromElement(element);

        Assert.Equal("1.2", target.RuntimeId);
        Assert.Equal("SaveButton", target.AutomationId);
        Assert.Equal("Save", target.Name);
        Assert.Equal("Button", target.ControlType);
        Assert.Equal(element.Bounds, target.LastBounds);
    }

    private static TrackedTarget Target() =>
        new("1.2", "SaveButton", "Save", "Button", new ScreenRect(0, 0, 10, 10));
}
