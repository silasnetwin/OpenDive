using OpenDive.Core.Automation;

namespace OpenDive.Automation.Execution;

public sealed class ExecutionController : IExecutionControl, IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource _emergency = new();
    private TaskCompletionSource _resume = CompletedSource();
    private bool _isPaused;
    private string? _pauseReason;
    private string? _emergencyReason;
    private bool _disposed;

    public CancellationToken EmergencyToken => _emergency.Token;

    public bool IsPaused
    {
        get
        {
            lock (_gate)
            {
                return _isPaused;
            }
        }
    }

    public string? PauseReason
    {
        get
        {
            lock (_gate)
            {
                return _pauseReason;
            }
        }
    }

    public string? EmergencyReason
    {
        get
        {
            lock (_gate)
            {
                return _emergencyReason;
            }
        }
    }

    public event EventHandler<ExecutionPausedEventArgs>? Paused;

    public event EventHandler? Resumed;

    public event EventHandler? EmergencyStopRequested;

    public void Pause(string reason)
    {
        lock (_gate)
        {
            if (_isPaused || _emergency.IsCancellationRequested)
            {
                return;
            }

            _isPaused = true;
            _pauseReason = reason;
            _resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        Paused?.Invoke(this, new ExecutionPausedEventArgs(reason, StepIndex: null));
    }

    public void Resume()
    {
        TaskCompletionSource resume;
        lock (_gate)
        {
            if (!_isPaused || _emergency.IsCancellationRequested)
            {
                return;
            }

            _isPaused = false;
            _pauseReason = null;
            resume = _resume;
            _resume = CompletedSource();
        }

        resume.TrySetResult();
        Resumed?.Invoke(this, EventArgs.Empty);
    }

    public void EmergencyStop(string reason)
    {
        lock (_gate)
        {
            if (_emergency.IsCancellationRequested)
            {
                return;
            }

            _emergencyReason = reason;
            _isPaused = false;
            _pauseReason = null;
            _emergency.Cancel();
        }

        EmergencyStopRequested?.Invoke(this, EventArgs.Empty);
    }

    public async Task WaitWhilePausedAsync(CancellationToken cancellationToken = default)
    {
        Task wait;
        lock (_gate)
        {
            if (!_isPaused)
            {
                return;
            }

            wait = _resume.Task;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _emergency.Token);
        await wait.WaitAsync(linked.Token).ConfigureAwait(false);
    }

    /// <summary>
    /// Prepares the controller for a new session. Only call this when no previous
    /// execution is still running.
    /// </summary>
    public void Reset()
    {
        lock (_gate)
        {
            _emergency.Dispose();
            _emergency = new CancellationTokenSource();
            _resume = CompletedSource();
            _isPaused = false;
            _pauseReason = null;
            _emergencyReason = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _emergency.Cancel();
        _emergency.Dispose();
    }

    private static TaskCompletionSource CompletedSource()
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.SetResult();
        return source;
    }
}
