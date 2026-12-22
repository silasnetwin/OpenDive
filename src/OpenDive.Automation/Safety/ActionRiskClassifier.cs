using OpenDive.Core.Automation;

namespace OpenDive.Automation.Safety;

public sealed class ActionRiskClassifier
{
    public ActionRisk Classify(ActionStep step, TargetResolution? target)
    {
        ArgumentNullException.ThrowIfNull(step);
        var risk = Max(step.RiskHint, BaseRisk(step.Action.Kind));

        if (target?.Element is { IsPassword: true }
            && step.Action.Kind is AutomationActionKind.TypeText or AutomationActionKind.SetValue)
        {
            return ActionRisk.Critical;
        }

        if (step.Action.Kind == AutomationActionKind.PressKey && IsDangerousChord(step.Action.Key))
        {
            risk = Max(risk, ActionRisk.High);
        }

        return risk;
    }

    private static ActionRisk BaseRisk(AutomationActionKind kind) => kind switch
    {
        AutomationActionKind.MovePointer => ActionRisk.Low,
        AutomationActionKind.Click => ActionRisk.Medium,
        AutomationActionKind.DoubleClick => ActionRisk.Medium,
        AutomationActionKind.Drag => ActionRisk.Medium,
        AutomationActionKind.TypeText => ActionRisk.Low,
        AutomationActionKind.PressKey => ActionRisk.Low,
        AutomationActionKind.Scroll => ActionRisk.Low,
        AutomationActionKind.FocusElement => ActionRisk.Low,
        AutomationActionKind.InvokeElement => ActionRisk.Medium,
        AutomationActionKind.SetValue => ActionRisk.Medium,
        AutomationActionKind.ToggleElement => ActionRisk.Medium,
        AutomationActionKind.SelectElement => ActionRisk.Medium,
        AutomationActionKind.Wait => ActionRisk.Low,
        _ => ActionRisk.Medium,
    };

    private static bool IsDangerousChord(string? chord)
    {
        if (string.IsNullOrWhiteSpace(chord))
        {
            return false;
        }

        var normalized = string.Join(
            '+',
            chord.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.ToLowerInvariant()));
        return normalized is "alt+f4"
            or "ctrl+shift+esc"
            or "win+r"
            or "win+x"
            or "win+l"
            or "win+d"
            or "ctrl+alt+delete";
    }

    private static ActionRisk Max(ActionRisk left, ActionRisk right) =>
        (ActionRisk)Math.Max((int)left, (int)right);
}
