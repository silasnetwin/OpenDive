using OpenDive.Core.Automation;

namespace OpenDive.Automation.Safety;

public sealed class DefaultSafetyPolicy : ISafetyPolicy
{
    private readonly ActionRiskClassifier _riskClassifier;

    public DefaultSafetyPolicy(ActionRiskClassifier riskClassifier)
    {
        _riskClassifier = riskClassifier ?? throw new ArgumentNullException(nameof(riskClassifier));
    }

    public SafetyDecision Evaluate(ActionEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var step = context.Step;
        var mode = context.Sequence.Mode;
        var risk = _riskClassifier.Classify(step, context.Target);

        if (mode == CompanionMode.Background)
        {
            if (!IsUiAutomationAction(step.Action.Kind))
            {
                return new SafetyDecision(
                    SafetyVerdict.Deny,
                    risk,
                    "Background mode only allows UI Automation actions; physical input would disturb the user.");
            }

            if (step.Action.Kind == AutomationActionKind.FocusElement)
            {
                return new SafetyDecision(
                    SafetyVerdict.Deny,
                    risk,
                    "Background mode must not steal focus.");
            }
        }

        if (mode is CompanionMode.DryRun or CompanionMode.Guide)
        {
            return new SafetyDecision(
                SafetyVerdict.Allow,
                risk,
                "Observation-only mode: the step will be visualized but not executed.");
        }

        if (step.Action.Target is not null
            && step.RequiresTargetValidation
            && context.Target is { IsUsable: false })
        {
            return new SafetyDecision(
                SafetyVerdict.Deny,
                risk,
                $"Target is not valid: {context.Target.Message}");
        }

        if (risk == ActionRisk.Critical)
        {
            return new SafetyDecision(
                SafetyVerdict.RequireConfirmation,
                risk,
                "Critical action requires explicit confirmation.");
        }

        if (risk == ActionRisk.High)
        {
            return new SafetyDecision(
                SafetyVerdict.RequireConfirmation,
                risk,
                "High-impact action requires explicit confirmation.");
        }

        return new SafetyDecision(SafetyVerdict.Allow, risk, "Allowed by the default safety policy.");
    }

    private static bool IsUiAutomationAction(AutomationActionKind kind) =>
        kind is AutomationActionKind.FocusElement
            or AutomationActionKind.InvokeElement
            or AutomationActionKind.SetValue
            or AutomationActionKind.ToggleElement
            or AutomationActionKind.SelectElement
            or AutomationActionKind.Wait;
}
