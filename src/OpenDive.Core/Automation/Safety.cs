namespace OpenDive.Core.Automation;

public enum ActionRisk
{
    Low,
    Medium,
    High,
    Critical,
}

public enum SafetyVerdict
{
    Allow,
    RequireConfirmation,
    Deny,
}

public sealed record SafetyDecision(SafetyVerdict Verdict, ActionRisk Risk, string Reason);

public sealed record ActionEvaluationContext(
    ActionSequence Sequence,
    ActionStep Step,
    ActionExecutionContext ExecutionContext,
    TargetResolution? Target);

public interface ISafetyPolicy
{
    SafetyDecision Evaluate(ActionEvaluationContext context);
}

public sealed record ConfirmationRequest(
    string Title,
    string Summary,
    string Details,
    ActionRisk Risk,
    string? TargetDescription = null,
    TimeSpan? Timeout = null);

public enum ConfirmationDecision
{
    Approved,
    Denied,
    TimedOut,
    Cancelled,
}

public sealed record ConfirmationResult(ConfirmationDecision Decision, string? Note = null)
{
    public bool IsApproved => Decision == ConfirmationDecision.Approved;
}

public interface IConfirmationService
{
    Task<ConfirmationResult> ConfirmAsync(
        ConfirmationRequest request,
        CancellationToken cancellationToken = default);
}
