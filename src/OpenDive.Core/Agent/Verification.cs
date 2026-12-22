using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Core.Agent;

public sealed record AgentVerification(
    VerificationKind Kind,
    bool Verified,
    string Reason,
    string? Expected,
    string? Actual);

public interface IOutcomeVerifier
{
    Task<AgentVerification> VerifyAsync(
        AgentVerificationSpec specification,
        ScreenObservation before,
        ScreenObservation after,
        ActionSequenceResult sequenceResult,
        CancellationToken cancellationToken = default);
}
