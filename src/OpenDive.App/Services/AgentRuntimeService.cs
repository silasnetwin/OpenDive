using Microsoft.Extensions.Logging;
using OpenDive.Agent.Decisions;
using OpenDive.Agent.Loop;
using OpenDive.Agent.Prompting;
using OpenDive.Agent.Providers;
using OpenDive.Automation.Input;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Sessions;
using OpenDive.Core.Settings;
using OpenDive.Platform.Sessions;
using System.Windows.Threading;

namespace OpenDive.App.Services;

/// <summary>
/// Owns the app-side agent session: provider selection, the agent loop, the
/// execution controller, input-hook safety and the status stream consumed by the
/// pill. It never runs a second session concurrently.
/// </summary>
public sealed class AgentRuntimeService : IDisposable
{
    private readonly AgentLoop _loop;
    private readonly ProviderFactory _providerFactory;
    private readonly IExecutionControl _executionControl;
    private readonly ObservableConfirmationService _confirmationService;
    private readonly UserInputMonitor _inputMonitor;
    private readonly SessionHistoryStore _history;
    private readonly Dispatcher? _dispatcher;
    private readonly ILogger<AgentRuntimeService> _logger;
    private readonly SemaphoreSlim _startGate = new(1, 1);
    private readonly object _gate = new();
    private CancellationTokenSource? _run;
    private AppSettings _settings = new();
    private CompanionMode _mode = CompanionMode.Drive;
    private bool _awaitingUserAnswer;
    private bool _disposed;

    public AgentRuntimeService(
        IAgentObservationSource observations,
        ProviderFactory providerFactory,
        IActionExecutor actionExecutor,
        IOutcomeVerifier outcomeVerifier,
        IFastCommandHandler fastCommands,
        AgentDecisionParser decisionParser,
        AgentPromptBuilder promptBuilder,
        IExecutionControl executionControl,
        ObservableConfirmationService confirmationService,
        UserInputMonitor inputMonitor,
        SessionHistoryStore history,
        ILogger<AgentLoop> loopLogger,
        ILogger<AgentRuntimeService> logger)
    {
        ArgumentNullException.ThrowIfNull(observations);
        _providerFactory = providerFactory ?? throw new ArgumentNullException(nameof(providerFactory));
        _executionControl = executionControl ?? throw new ArgumentNullException(nameof(executionControl));
        _confirmationService = confirmationService ?? throw new ArgumentNullException(nameof(confirmationService));
        _inputMonitor = inputMonitor ?? throw new ArgumentNullException(nameof(inputMonitor));
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatcher = System.Windows.Application.Current?.Dispatcher;

        _loop = new AgentLoop(
            observations,
            new UnconfiguredProvider(),
            actionExecutor,
            outcomeVerifier,
            fastCommands,
            decisionParser,
            promptBuilder,
            loopLogger);
        _loop.StatusChanged += OnLoopStatus;
        _loop.StepRecorded += OnStepRecorded;
        _confirmationService.ConfirmationRequested += OnConfirmationRequested;
        _confirmationService.ConfirmationResolved += OnConfirmationResolved;
        _executionControl.Paused += OnExecutionPaused;
        _executionControl.Resumed += OnExecutionResumed;
        _inputMonitor.UserInputDetected += OnUserInput;
        _inputMonitor.EmergencyStopRequested += OnEmergencyStopRequested;
    }

    public event EventHandler<AgentRuntimeStatus>? StatusChanged;

    public event EventHandler<AgentRunResult>? RunCompleted;

    public event EventHandler<AgentStepRecord>? StepRecorded;

    public event EventHandler? SettingsChanged;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _run is not null;
            }
        }
    }

    public CompanionMode CurrentMode => _mode;

    public AppSettings Settings => _settings;

    public AgentContext? Context => _loop.Context;

    public string ProviderText => DescribeProvider(_settings.Agent);

    public void UpdateSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        if (!IsRunning)
        {
            Publish(new AgentRuntimeStatus(
                AgentState.Idle,
                "Bereit",
                0,
                IsRunning: false,
                IsPaused: false,
                _mode,
                ProviderText));
        }
    }

    /// <summary>
    /// Starts one agent session. When a session is already running the text is
    /// treated as a barge-in instruction instead of a second run.
    /// </summary>
    public async Task<AgentRunResult?> StartAsync(
        string goal,
        CompanionMode mode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(goal);
        if (IsRunning)
        {
            SendUserInstruction(goal);
            return null;
        }

        await _startGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRunning)
            {
                SendUserInstruction(goal);
                return null;
            }

            var settings = _settings.Agent;
            _mode = mode;
            _executionControl.Reset();
            if (_awaitingUserAnswer)
            {
                // The previous run ended with a question. The answer continues the
                // same session instead of discarding its context.
                _loop.SendUserInstruction(goal);
            }
            else
            {
                _loop.Reset();
            }

            _awaitingUserAnswer = false;

            var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            lock (_gate)
            {
                _run = run;
            }

            Publish(new AgentRuntimeStatus(
                AgentState.Preparing,
                "Agent wird vorbereitet …",
                0,
                IsRunning: true,
                IsPaused: false,
                mode,
                ProviderText));

            IVisionLanguageProvider provider;
            try
            {
                provider = await _providerFactory.CreateAsync(settings, run.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Provider could not be created.");
                FinishRun();
                Publish(new AgentRuntimeStatus(
                    AgentState.Failed,
                    exception.Message,
                    0,
                    IsRunning: false,
                    IsPaused: false,
                    mode,
                    ProviderText));
                return null;
            }

            _loop.SwitchProvider(provider);
            ArmInputMonitor();
            try
            {
                var options = new AgentSessionOptions
                {
                    Goal = goal.Trim(),
                    Mode = mode,
                    MaxTurns = Math.Max(1, settings.MaxTurns),
                    MaxActions = Math.Max(1, settings.MaxTurns) * Math.Max(1, settings.MaxActionsPerTurn),
                    CustomInstructions = _settings.General.CustomInstructions,
                };
                var configuration = new AgentLoopConfiguration
                {
                    ModelId = string.Empty,
                    Temperature = settings.Temperature,
                    MaxOutputTokens = settings.MaxOutputTokens,
                    MaxImages = MaxImagesFor(settings),
                    Speed = settings.Speed,
                    InputSettleDelay = TimeSpan.FromMilliseconds(120),
                    EnableFastPath = settings.EnableFastPath,
                    RedactSensitiveData = !IsLocalProvider(settings),
                };

                var result = await Task
                    .Run(() => _loop.RunAsync(options, configuration, run.Token), CancellationToken.None)
                    .ConfigureAwait(false);
                RecordHistory(result, goal.Trim(), mode, provider);
                Publish(new AgentRuntimeStatus(
                    StateFor(result.Outcome),
                    result.Message,
                    result.Steps.Count,
                    IsRunning: false,
                    IsPaused: false,
                    mode,
                    ProviderText));
                _awaitingUserAnswer = result.Outcome == AgentSessionOutcome.NeedsUser;
                Post(() => RunCompleted?.Invoke(this, result));
                return result;
            }
            finally
            {
                _inputMonitor.Disarm();
                FinishRun();
            }
        }
        finally
        {
            _startGate.Release();
        }
    }

    public void SendUserInstruction(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _loop.SendUserInstruction(text);
        if (_executionControl.IsPaused
            && _executionControl.PauseReason?.StartsWith("Nutzereingabe", StringComparison.Ordinal) == true)
        {
            _executionControl.Resume();
        }
    }

    public void TogglePause()
    {
        if (!IsRunning)
        {
            return;
        }

        if (_executionControl.IsPaused)
        {
            _executionControl.Resume();
        }
        else
        {
            _executionControl.Pause("Pause durch Nutzer");
        }
    }

    public void Stop()
    {
        CancellationTokenSource? run;
        lock (_gate)
        {
            run = _run;
        }

        try
        {
            run?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The run finished between the check and the cancel.
        }

        if (run is not null)
        {
            _executionControl.EmergencyStop("Stopp durch Nutzer");
        }
    }

    public Task<IReadOnlyList<ModelDescriptor>> ListOllamaModelsAsync(
        CancellationToken cancellationToken = default) =>
        _providerFactory.CreateOllamaDiscovery(_settings.Agent).ListModelsAsync(cancellationToken);

    private void ArmInputMonitor()
    {
        try
        {
            _inputMonitor.EnsureOperational();
            _inputMonitor.Arm();
        }
        catch (InvalidOperationException exception)
        {
            _logger.LogWarning(exception, "Global input hooks are unavailable; the kill switch is limited.");
        }
    }

    private void OnUserInput(object? sender, UserInputEventArgs args)
    {
        if (!IsRunning || _executionControl.IsPaused)
        {
            return;
        }

        _executionControl.Pause($"Nutzereingabe: {args.Kind}");
    }

    private void OnEmergencyStopRequested(object? sender, EventArgs args)
    {
        if (!IsRunning)
        {
            return;
        }

        _logger.LogWarning("Double-Escape kill switch triggered.");
        Stop();
    }

    private void OnExecutionPaused(object? sender, ExecutionPausedEventArgs args) =>
        Publish(new AgentRuntimeStatus(
            AgentState.Paused,
            $"Pausiert: {args.Reason}",
            args.StepIndex ?? 0,
            IsRunning,
            IsPaused: true,
            _mode,
            ProviderText));

    private void OnExecutionResumed(object? sender, EventArgs args) =>
        Publish(new AgentRuntimeStatus(
            AgentState.Executing,
            "Fortgesetzt",
            0,
            IsRunning,
            IsPaused: false,
            _mode,
            ProviderText));

    private void OnConfirmationRequested(object? sender, ConfirmationRequest request) =>
        Publish(new AgentRuntimeStatus(
            AgentState.AwaitingConfirmation,
            request.Summary,
            0,
            IsRunning,
            _executionControl.IsPaused,
            _mode,
            ProviderText,
            request.Title));

    private void OnConfirmationResolved(object? sender, ConfirmationResult result) =>
        Publish(new AgentRuntimeStatus(
            result.IsApproved ? AgentState.Executing : AgentState.NeedsUser,
            result.IsApproved ? "Bestätigt – Aktion läuft." : "Bestätigung abgelehnt.",
            0,
            IsRunning,
            _executionControl.IsPaused,
            _mode,
            ProviderText));

    private void OnLoopStatus(object? sender, AgentStatusEvent status) =>
        Publish(new AgentRuntimeStatus(
            status.State,
            status.Message,
            status.StepIndex,
            IsRunning,
            _executionControl.IsPaused,
            _mode,
            ProviderText,
            status.Detail));

    private void OnStepRecorded(object? sender, AgentStepRecord step) =>
        Post(() => StepRecorded?.Invoke(this, step));

    private void RecordHistory(
        AgentRunResult result,
        string goal,
        CompanionMode mode,
        IVisionLanguageProvider provider)
    {
        var entry = new SessionHistoryEntry(
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow - result.Duration,
            goal,
            mode.ToString(),
            DescribeProvider(_settings.Agent),
            provider.ProviderId,
            result.Outcome.ToString(),
            result.Duration,
            result.Steps.Count,
            result.Steps.Sum(step => step.ActionDescriptions.Count),
            EstimatedCostUsd: null,
            result.Message);
        _ = SaveHistoryAsync(entry);
    }

    private async Task SaveHistoryAsync(SessionHistoryEntry entry)
    {
        try
        {
            await _history.AddAsync(entry).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Session history could not be saved.");
        }
    }

    private void FinishRun()
    {
        CancellationTokenSource? run;
        lock (_gate)
        {
            run = _run;
            _run = null;
        }

        run?.Dispose();
    }

    private void Publish(AgentRuntimeStatus status)
    {
        Post(() => StatusChanged?.Invoke(this, status));
    }

    private void Post(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.BeginInvoke(action);
    }

    private static int MaxImagesFor(AgentSettings settings) =>
        IsLocalProvider(settings) || settings.AllowCloudScreenshots ? 2 : 0;

    private static bool IsLocalProvider(AgentSettings settings) =>
        settings.ActiveProvider switch
        {
            AgentProviderKind.Ollama => true,
            AgentProviderKind.CustomOpenAI => Uri.TryCreate(
                    settings.CustomBaseUrl,
                    UriKind.Absolute,
                    out var uri)
                && uri.IsLoopback,
            _ => false,
        };

    private static string DescribeProvider(AgentSettings settings) =>
        settings.ActiveProvider switch
        {
            AgentProviderKind.Ollama => $"Ollama · {settings.OllamaModel}",
            AgentProviderKind.CodexCli => "Codex CLI",
            AgentProviderKind.CustomOpenAI => $"Custom · {Fallback(settings.CloudModel)}",
            _ => $"{settings.ActiveProvider} · {Fallback(settings.CloudModel)}",
        };

    private static string Fallback(string value) =>
        string.IsNullOrWhiteSpace(value) ? "Modell wählen" : value;

    private static AgentState StateFor(AgentSessionOutcome outcome) =>
        outcome switch
        {
            AgentSessionOutcome.Completed or AgentSessionOutcome.FastPath => AgentState.Completed,
            AgentSessionOutcome.NeedsUser => AgentState.NeedsUser,
            AgentSessionOutcome.Unverified => AgentState.Unverified,
            AgentSessionOutcome.Failed => AgentState.Failed,
            AgentSessionOutcome.Stopped => AgentState.Stopped,
            AgentSessionOutcome.Paused => AgentState.Paused,
            _ => AgentState.Idle,
        };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _loop.StatusChanged -= OnLoopStatus;
        _loop.StepRecorded -= OnStepRecorded;
        _confirmationService.ConfirmationRequested -= OnConfirmationRequested;
        _confirmationService.ConfirmationResolved -= OnConfirmationResolved;
        _executionControl.Paused -= OnExecutionPaused;
        _executionControl.Resumed -= OnExecutionResumed;
        _inputMonitor.UserInputDetected -= OnUserInput;
        _inputMonitor.EmergencyStopRequested -= OnEmergencyStopRequested;
        Stop();
    }

    /// <summary>
    /// Placeholder used until <see cref="UpdateSettings"/> selects a real provider.
    /// It fails loudly instead of silently doing nothing.
    /// </summary>
    private sealed class UnconfiguredProvider : IVisionLanguageProvider
    {
        public AgentProviderKind Kind => AgentProviderKind.Ollama;

        public string ProviderId => "unconfigured";

        public Task<ProviderCompletion> CompleteAsync(
            ProviderRequest request,
            CancellationToken cancellationToken = default) =>
            throw new ProviderConfigurationException("No agent provider is configured.");
    }
}

public sealed record AgentRuntimeStatus(
    AgentState State,
    string Message,
    int StepIndex,
    bool IsRunning,
    bool IsPaused,
    CompanionMode Mode,
    string ProviderText,
    string? Detail = null);
