namespace OpenDive.Core.Automation;

public sealed record ExecutionPausedEventArgs(string Reason, int? StepIndex);

public interface IExecutionControl
{
    CancellationToken EmergencyToken { get; }

    bool IsPaused { get; }

    string? PauseReason { get; }

    string? EmergencyReason { get; }

    event EventHandler<ExecutionPausedEventArgs>? Paused;

    event EventHandler? Resumed;

    event EventHandler? EmergencyStopRequested;

    void Pause(string reason);

    void Resume();

    void EmergencyStop(string reason);

    Task WaitWhilePausedAsync(CancellationToken cancellationToken = default);
}
