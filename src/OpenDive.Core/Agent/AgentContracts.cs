using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Core.Agent;

public enum AgentState
{
    Idle,
    Preparing,
    Observing,
    Planning,
    AwaitingConfirmation,
    Executing,
    Verifying,
    Paused,
    Completed,
    NeedsUser,
    Unverified,
    Failed,
    Stopped,
}

public enum AgentProviderKind
{
    Ollama,
    OpenAI,
    Anthropic,
    Gemini,
    OpenRouter,
    CustomOpenAI,
    CodexCli,
}

public enum AgentMessageSource
{
    Text,
    Voice,
    System,
}

public sealed record AgentUserMessage(
    string Text,
    DateTimeOffset Timestamp,
    AgentMessageSource Source);

public sealed record AgentStatusEvent(
    AgentState State,
    string Message,
    int StepIndex = 0,
    string? Detail = null);

public sealed record AgentSessionOptions
{
    public required string Goal { get; init; }

    public CompanionMode Mode { get; init; } = CompanionMode.Drive;

    public AgentProviderKind? ProviderOverride { get; init; }

    public int MaxTurns { get; init; } = 12;

    public int MaxActions { get; init; } = 24;

    public TimeSpan MaxDuration { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// User preferences from the settings. They are context, never a safety bypass.
    /// </summary>
    public string? CustomInstructions { get; init; }
}

public enum AgentSessionOutcome
{
    Completed,
    FastPath,
    Paused,
    Stopped,
    Failed,
    Unverified,
    NeedsUser,
}

public sealed record AgentStepRecord(
    int Index,
    string Summary,
    IReadOnlyList<string> ActionDescriptions,
    ActionSequenceStatus Status,
    string Verification,
    DateTimeOffset Timestamp);

public sealed record AgentRunResult(
    AgentSessionOutcome Outcome,
    string Message,
    string? FinalAnswer,
    IReadOnlyList<AgentStepRecord> Steps,
    TimeSpan Duration);

public interface IAgentObservationSource
{
    Task<ScreenObservation> CaptureAsync(bool agentIsActing, CancellationToken cancellationToken = default);
}

public sealed record AgentLoopConfiguration
{
    public string ModelId { get; init; } = string.Empty;

    public double Temperature { get; init; } = 0.1;

    public int MaxOutputTokens { get; init; } = 2048;

    public int MaxImages { get; init; } = 2;

    public InputSpeedProfile Speed { get; init; } = InputSpeedProfile.Balanced;

    public TimeSpan InputSettleDelay { get; init; } = TimeSpan.FromMilliseconds(100);

    public bool EnableFastPath { get; init; } = true;

    /// <summary>
    /// Redacts secret-like UI text before it reaches a cloud provider. Local
    /// providers keep the raw digest so the agent sees exact on-screen values.
    /// </summary>
    public bool RedactSensitiveData { get; init; }
}

public interface IAgentClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemAgentClock : IAgentClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
