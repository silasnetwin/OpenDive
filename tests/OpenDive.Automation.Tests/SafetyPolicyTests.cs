using OpenDive.Automation.Safety;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Automation.Tests;

public sealed class SafetyPolicyTests
{
    private static readonly TrackedTarget Target =
        new("1.2", "SaveButton", "Save", "Button", new ScreenRect(10, 20, 100, 30));

    private static readonly ActionRiskClassifier Classifier = new();
    private static readonly DefaultSafetyPolicy Policy = new(Classifier);

    [Fact]
    public void Classifier_PasswordTargetEscalatesToCritical()
    {
        var step = Step(AutomationAction.Type("secret"));

        var risk = Classifier.Classify(step, Resolved(isPassword: true));

        Assert.Equal(ActionRisk.Critical, risk);
    }

    [Fact]
    public void Classifier_DangerousChordIsHigh()
    {
        var step = Step(AutomationAction.PressKey("Alt+F4"));

        Assert.Equal(ActionRisk.High, Classifier.Classify(step, null));
    }

    [Fact]
    public void Classifier_KeepsHigherRiskHint()
    {
        var step = Step(AutomationAction.Move(new ScreenPoint(1, 1)), ActionRisk.Critical);

        Assert.Equal(ActionRisk.Critical, Classifier.Classify(step, null));
    }

    [Fact]
    public void Policy_BackgroundDeniesPhysicalInput()
    {
        var step = Step(AutomationAction.Click(new ScreenPoint(100, 100)));

        var decision = Policy.Evaluate(Context(CompanionMode.Background, step, null));

        Assert.Equal(SafetyVerdict.Deny, decision.Verdict);
    }

    [Fact]
    public void Policy_BackgroundDeniesFocus()
    {
        var step = Step(new AutomationAction
        {
            Kind = AutomationActionKind.FocusElement,
            Target = Target,
        });

        var decision = Policy.Evaluate(Context(CompanionMode.Background, step, Resolved()));

        Assert.Equal(SafetyVerdict.Deny, decision.Verdict);
    }

    [Fact]
    public void Policy_BackgroundAllowsUiAutomationInvoke()
    {
        var step = Step(AutomationAction.Invoke(Target));

        var decision = Policy.Evaluate(Context(CompanionMode.Background, step, Resolved()));

        Assert.Equal(SafetyVerdict.Allow, decision.Verdict);
    }

    [Fact]
    public void Policy_DryRunAllowsWithoutExecution()
    {
        var step = Step(AutomationAction.Click(new ScreenPoint(100, 100)));

        var decision = Policy.Evaluate(Context(CompanionMode.DryRun, step, null));

        Assert.Equal(SafetyVerdict.Allow, decision.Verdict);
    }

    [Fact]
    public void Policy_InvalidTargetIsDenied()
    {
        var step = Step(AutomationAction.Invoke(Target));
        var missing = new TargetResolution(
            TargetFreshness.Missing,
            null,
            null,
            "gone");

        var decision = Policy.Evaluate(Context(CompanionMode.Drive, step, missing));

        Assert.Equal(SafetyVerdict.Deny, decision.Verdict);
    }

    [Fact]
    public void Policy_CriticalRiskRequiresConfirmation()
    {
        var step = Step(AutomationAction.Type("secret"), ActionRisk.Critical);

        var decision = Policy.Evaluate(Context(CompanionMode.Drive, step, null));

        Assert.Equal(SafetyVerdict.RequireConfirmation, decision.Verdict);
        Assert.Equal(ActionRisk.Critical, decision.Risk);
    }

    private static ActionStep Step(
        AutomationAction action,
        ActionRisk risk = ActionRisk.Medium,
        bool requiresTargetValidation = true) =>
        new("step-1", action, "Test step", risk, null, requiresTargetValidation);

    private static ActionSequence Sequence(CompanionMode mode, ActionStep step) =>
        new("seq-1", "Test goal", mode, [step]);

    private static ActionEvaluationContext Context(
        CompanionMode mode,
        ActionStep step,
        TargetResolution? target) =>
        new(Sequence(mode, step), step, new ActionExecutionContext(), target);

    private static TargetResolution Resolved(bool isPassword = false)
    {
        var element = new UiElementSnapshot(
            "e0001",
            null,
            0,
            "Button",
            "Save",
            "SaveButton",
            new ScreenRect(10, 20, 100, 30),
            IsEnabled: true,
            IsOffscreen: false,
            IsPassword: isPassword,
            Value: null,
            [],
            42,
            0,
            "1.2");
        return new TargetResolution(TargetFreshness.Fresh, element, element.Bounds, "ok");
    }
}
