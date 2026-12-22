using OpenDive.Core.Automation;

namespace OpenDive.Core.Agent;

public enum VerificationKind
{
    None,
    UiTreeChanged,
    ForegroundWindowChanged,
    ElementValue,
    TextAppears,
    VisualChanged,
    ActionSequenceChanged,
}

public sealed record PlannedAction(
    AutomationAction Action,
    string Description,
    ActionRisk RiskHint = ActionRisk.Medium,
    string? TargetElementId = null);

public sealed record AgentVerificationSpec(
    VerificationKind Kind,
    TrackedTarget? Target,
    string? ExpectedValue,
    string? ExpectedText,
    TimeSpan Timeout,
    string? TargetElementId = null);

public sealed record AgentDecision(
    string Summary,
    IReadOnlyList<PlannedAction> Actions,
    bool Done,
    string? FinalAnswer,
    AgentVerificationSpec? Verification,
    IReadOnlyDictionary<string, string> Memory,
    string? Question)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Summary))
        {
            throw new ArgumentException("A decision needs a short summary.", nameof(Summary));
        }

        if (Actions.Count == 0 && !Done && string.IsNullOrWhiteSpace(Question))
        {
            throw new ArgumentException("A decision needs actions, a question, or done=true.");
        }

        if (Done && Actions.Count > 0 && Verification is null)
        {
            throw new ArgumentException("done=true after actions requires a verification spec.");
        }

        foreach (var action in Actions)
        {
            ArgumentNullException.ThrowIfNull(action);
            action.Action.Validate();
        }
    }
}
