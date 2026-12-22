using System.Text;
using Microsoft.Extensions.Logging;
using OpenDive.Agent.Decisions;
using OpenDive.Agent.Prompting;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;
using OpenDive.Core.Settings;

namespace OpenDive.Agent.Loop;

/// <summary>
/// One continuing agent session. The context survives barge-ins and provider switches;
/// done=true is rejected until the outcome verifier confirms the requested change.
/// </summary>
public sealed class AgentLoop
{
    private const int MaximumDecisionParseFailures = 2;
    private const int MaximumVerificationAttempts = 3;
    private readonly IAgentObservationSource _observations;
    private readonly IActionExecutor _actionExecutor;
    private readonly IOutcomeVerifier _outcomeVerifier;
    private readonly IFastCommandHandler _fastCommands;
    private readonly AgentDecisionParser _decisionParser;
    private readonly AgentPromptBuilder _promptBuilder;
    private readonly ILogger<AgentLoop> _logger;
    private readonly IAgentClock _clock;
    private readonly object _gate = new();
    private IVisionLanguageProvider _provider;
    private AgentContext? _context;
    private ActionSequenceResult? _lastSequenceResult;

    public AgentLoop(
        IAgentObservationSource observations,
        IVisionLanguageProvider provider,
        IActionExecutor actionExecutor,
        IOutcomeVerifier outcomeVerifier,
        IFastCommandHandler fastCommands,
        AgentDecisionParser decisionParser,
        AgentPromptBuilder promptBuilder,
        ILogger<AgentLoop> logger,
        IAgentClock? clock = null)
    {
        _observations = observations ?? throw new ArgumentNullException(nameof(observations));
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _actionExecutor = actionExecutor ?? throw new ArgumentNullException(nameof(actionExecutor));
        _outcomeVerifier = outcomeVerifier ?? throw new ArgumentNullException(nameof(outcomeVerifier));
        _fastCommands = fastCommands ?? throw new ArgumentNullException(nameof(fastCommands));
        _decisionParser = decisionParser ?? throw new ArgumentNullException(nameof(decisionParser));
        _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _clock = clock ?? new SystemAgentClock();
    }

    public event EventHandler<AgentStatusEvent>? StatusChanged;

    public event EventHandler<AgentStepRecord>? StepRecorded;

    public AgentContext? Context
    {
        get
        {
            lock (_gate)
            {
                return _context;
            }
        }
    }

    public void SwitchProvider(IVisionLanguageProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (_gate)
        {
            _provider = provider;
        }
    }

    public void SendUserInstruction(string text, AgentMessageSource source = AgentMessageSource.Text)
    {
        lock (_gate)
        {
            _context?.ApplyUserInstruction(text, source);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _context = null;
            _lastSequenceResult = null;
        }
    }

    public async Task<AgentRunResult> RunAsync(
        AgentSessionOptions options,
        AgentLoopConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);
        var startedAt = _clock.UtcNow;
        var runSteps = new List<AgentStepRecord>();
        var actionCount = 0;
        var parseFailures = 0;
        var verificationFailures = 0;
        var lastError = (string?)null;
        var lastVerificationFailure = (string?)null;
        var signatures = new Queue<string>();
        var turn = 0;

        AgentContext context;
        bool isNewSession;
        lock (_gate)
        {
            isNewSession = _context is null;
            _context ??= new AgentContext(options.Goal);
            context = _context;
        }

        if (isNewSession && configuration.EnableFastPath)
        {
            var fast = await _fastCommands.TryHandleAsync(context.ActiveGoal, cancellationToken)
                .ConfigureAwait(false);
            if (fast.Handled)
            {
                Publish(new AgentStatusEvent(
                    fast.Success ? AgentState.Completed : AgentState.NeedsUser,
                    fast.Message));
                return new AgentRunResult(
                    fast.Success ? AgentSessionOutcome.FastPath : AgentSessionOutcome.NeedsUser,
                    fast.Message,
                    fast.Success ? fast.Message : null,
                    [],
                    _clock.UtcNow - startedAt);
            }
        }

        try
        {
            while (turn < options.MaxTurns)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_clock.UtcNow - startedAt > options.MaxDuration)
                {
                    return Fail("Maximale Dauer der Aufgabe erreicht.", runSteps, startedAt);
                }

                turn++;
                Publish(new AgentStatusEvent(AgentState.Observing, "Bildschirm wird erfasst …", turn));

                ScreenObservation observation;
                try
                {
                    observation = await _observations.CaptureAsync(agentIsActing: false, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    return Fail($"Beobachtung fehlgeschlagen: {exception.Message}", runSteps, startedAt);
                }

                Publish(new AgentStatusEvent(AgentState.Planning, "Modell plant den nächsten Schritt …", turn));
                IReadOnlyList<AgentMessage> messages;
                lock (_gate)
                {
                    messages = _promptBuilder.BuildMessages(
                        context,
                        observation,
                        options.Mode,
                        lastError,
                        lastVerificationFailure,
                        redactSensitiveData: configuration.RedactSensitiveData,
                        customInstructions: options.CustomInstructions);
                }

                IVisionLanguageProvider provider;
                lock (_gate)
                {
                    provider = _provider;
                }

                ProviderCompletion completion;
                try
                {
                    completion = await provider.CompleteAsync(
                        new ProviderRequest(
                            configuration.ModelId,
                            messages,
                            observation.Monitors
                                .Select(monitor => monitor.Image)
                                .Take(Math.Max(0, configuration.MaxImages))
                                .ToArray(),
                            JsonSchema: null,
                            configuration.Temperature,
                            configuration.MaxOutputTokens),
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Provider call failed.");
                    return Fail($"Provider-Fehler: {exception.Message}", runSteps, startedAt);
                }

                AgentDecision decision;
                try
                {
                    decision = _decisionParser.Parse(completion.Text, observation.Ui);
                    parseFailures = 0;
                    lastError = null;
                }
                catch (AgentDecisionException exception)
                {
                    parseFailures++;
                    lastError = exception.Message;
                    _logger.LogWarning("Decision could not be parsed ({Failures}): {Message}", parseFailures, exception.Message);
                    if (parseFailures >= MaximumDecisionParseFailures)
                    {
                        return Fail($"Modellantwort war zweimal ungültig: {exception.Message}", runSteps, startedAt);
                    }

                    continue;
                }

                lock (_gate)
                {
                    context.Remember(decision.Memory);
                }

                if (!string.IsNullOrWhiteSpace(decision.Question) && decision.Actions.Count == 0)
                {
                    Publish(new AgentStatusEvent(AgentState.NeedsUser, decision.Question, turn));
                    return new AgentRunResult(
                        AgentSessionOutcome.NeedsUser,
                        decision.Question,
                        decision.Question,
                        runSteps,
                        _clock.UtcNow - startedAt);
                }

                var signature = Signature(decision);
                signatures.Enqueue(signature);
                while (signatures.Count > 3)
                {
                    signatures.Dequeue();
                }

                if (signatures.Count == 3 && signatures.Distinct(StringComparer.Ordinal).Count() == 1)
                {
                    return Fail("Der Agent wiederholt denselben Schritt ohne Fortschritt.", runSteps, startedAt);
                }

                if (decision.Actions.Count > 0)
                {
                    actionCount += decision.Actions.Count;
                    if (actionCount > options.MaxActions)
                    {
                        return Fail("Maximale Aktionsanzahl erreicht.", runSteps, startedAt);
                    }

                    Publish(new AgentStatusEvent(AgentState.Executing, decision.Summary, turn));
                    var sequence = new ActionSequence(
                        $"turn-{turn}-{Guid.NewGuid():N}",
                        context.ActiveGoal,
                        options.Mode,
                        decision.Actions
                            .Select((planned, index) => new ActionStep(
                                $"s{index + 1}",
                                planned.Action,
                                planned.Description,
                                planned.RiskHint,
                                ExpectedOutcome: null,
                                RequiresTargetValidation: planned.Action.Target is not null))
                            .ToArray(),
                        observation.Ui.RootWindowHandle);
                    var execution = await _actionExecutor.ExecuteAsync(
                        sequence,
                        new ActionExecutionContext
                        {
                            Speed = configuration.Speed,
                            InputSettleDelay = configuration.InputSettleDelay,
                        },
                        cancellationToken).ConfigureAwait(false);
                    _lastSequenceResult = execution;

                    if (execution.Status is ActionSequenceStatus.Failed
                        or ActionSequenceStatus.Denied
                        or ActionSequenceStatus.Stopped
                        or ActionSequenceStatus.Paused)
                    {
                        var outcome = execution.Status == ActionSequenceStatus.Stopped
                            ? AgentSessionOutcome.Stopped
                            : AgentSessionOutcome.Failed;
                        RecordStep(runSteps, context, decision, execution, "Sequenz nicht abgeschlossen.");
                        return new AgentRunResult(
                            outcome,
                            execution.Message,
                            null,
                            runSteps,
                            _clock.UtcNow - startedAt);
                    }
                }

                var verificationText = "nicht angefordert";
                if (decision.Verification is not null)
                {
                    if (decision.Verification.Kind == VerificationKind.None)
                    {
                        lastVerificationFailure = "Eine Verifikation mit kind=None ist nicht verwertbar.";
                        verificationFailures++;
                        if (verificationFailures >= MaximumVerificationAttempts)
                        {
                            return Unverified(lastVerificationFailure, runSteps, startedAt);
                        }

                        continue;
                    }

                    Publish(new AgentStatusEvent(AgentState.Verifying, "Ergebnis wird geprüft …", turn));
                    var verification = await VerifyWithRetryAsync(
                        decision.Verification,
                        observation,
                        _lastSequenceResult,
                        cancellationToken).ConfigureAwait(false);
                    verificationText = verification.Verified
                        ? "verifiziert"
                        : $"fehlgeschlagen: {verification.Reason}";
                    if (!verification.Verified)
                    {
                        if (decision.Actions.Count > 0 && _lastSequenceResult is { } failedExecution)
                        {
                            RecordStep(runSteps, context, decision, failedExecution, verificationText);
                        }

                        lastVerificationFailure = verification.Reason;
                        verificationFailures++;
                        if (verificationFailures >= MaximumVerificationAttempts)
                        {
                            return Unverified(verification.Reason, runSteps, startedAt);
                        }

                        continue;
                    }

                    lastVerificationFailure = null;
                }

                if (decision.Done)
                {
                    var hadActions = actionCount > 0 || context.Steps.Count > 0;
                    if (hadActions && decision.Verification is null)
                    {
                        if (decision.Actions.Count > 0 && _lastSequenceResult is { } unverifiedExecution)
                        {
                            RecordStep(runSteps, context, decision, unverifiedExecution, "keine Verifikation");
                        }

                        lastVerificationFailure =
                            "done=true nach Aktionen erfordert eine Verifikationsspezifikation.";
                        verificationFailures++;
                        if (verificationFailures >= MaximumVerificationAttempts)
                        {
                            return Unverified(lastVerificationFailure, runSteps, startedAt);
                        }

                        continue;
                    }

                    if (decision.Actions.Count > 0)
                    {
                        RecordStep(runSteps, context, decision, _lastSequenceResult!, verificationText);
                    }

                    var answer = decision.FinalAnswer ?? decision.Summary;
                    Publish(new AgentStatusEvent(AgentState.Completed, answer, turn));
                    return new AgentRunResult(
                        AgentSessionOutcome.Completed,
                        answer,
                        answer,
                        runSteps,
                        _clock.UtcNow - startedAt);
                }

                if (decision.Actions.Count > 0 && _lastSequenceResult is { } result)
                {
                    RecordStep(runSteps, context, decision, result, verificationText);
                }

                if (options.Mode is CompanionMode.DryRun or CompanionMode.Guide)
                {
                    var message = options.Mode == CompanionMode.DryRun
                        ? "Dry Run: geplante Sequenz erstellt."
                        : "Guide: visuelle Hinweise erstellt.";
                    Publish(new AgentStatusEvent(AgentState.Completed, message, turn));
                    return new AgentRunResult(
                        AgentSessionOutcome.Completed,
                        message,
                        null,
                        runSteps,
                        _clock.UtcNow - startedAt);
                }

                lock (_gate)
                {
                    context.IncrementTurn();
                }
            }

            return Fail("Maximale Anzahl an Modell-Turns erreicht.", runSteps, startedAt);
        }
        catch (OperationCanceledException)
        {
            Publish(new AgentStatusEvent(AgentState.Stopped, "Session abgebrochen.", turn));
            return new AgentRunResult(
                AgentSessionOutcome.Stopped,
                "Session abgebrochen.",
                null,
                runSteps,
                _clock.UtcNow - startedAt);
        }
    }

    private async Task<AgentVerification> VerifyWithRetryAsync(
        AgentVerificationSpec specification,
        ScreenObservation before,
        ActionSequenceResult? sequenceResult,
        CancellationToken cancellationToken)
    {
        var effectiveSequence = sequenceResult
            ?? new ActionSequenceResult(
                "none",
                ActionSequenceStatus.Completed,
                [],
                0,
                CanResume: false,
                "No actions were executed in this turn.");
        var deadline = _clock.UtcNow + specification.Timeout;
        AgentVerification last;
        do
        {
            var after = await _observations.CaptureAsync(agentIsActing: false, cancellationToken)
                .ConfigureAwait(false);
            last = await _outcomeVerifier.VerifyAsync(
                specification,
                before,
                after,
                effectiveSequence,
                cancellationToken).ConfigureAwait(false);
            if (last.Verified)
            {
                return last;
            }

            await Task.Delay(150, cancellationToken).ConfigureAwait(false);
        }
        while (_clock.UtcNow < deadline);

        return last;
    }

    private void RecordStep(
        List<AgentStepRecord> runSteps,
        AgentContext context,
        AgentDecision decision,
        ActionSequenceResult execution,
        string verification)
    {
        var record = new AgentStepRecord(
            runSteps.Count + 1,
            decision.Summary,
            decision.Actions.Select(action => action.Description).ToArray(),
            execution.Status,
            verification,
            _clock.UtcNow);
        runSteps.Add(record);
        lock (_gate)
        {
            context.AddStep(record);
        }

        try
        {
            StepRecorded?.Invoke(this, record);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Step event handler failed.");
        }
    }

    private AgentRunResult Fail(string message, List<AgentStepRecord> steps, DateTimeOffset startedAt)
    {
        Publish(new AgentStatusEvent(AgentState.Failed, message));
        return new AgentRunResult(
            AgentSessionOutcome.Failed,
            message,
            null,
            steps,
            _clock.UtcNow - startedAt);
    }

    private AgentRunResult Unverified(string reason, List<AgentStepRecord> steps, DateTimeOffset startedAt)
    {
        Publish(new AgentStatusEvent(AgentState.Unverified, reason));
        return new AgentRunResult(
            AgentSessionOutcome.Unverified,
            $"Ergebnis nicht verifiziert: {reason}",
            null,
            steps,
            _clock.UtcNow - startedAt);
    }

    private void Publish(AgentStatusEvent status)
    {
        try
        {
            StatusChanged?.Invoke(this, status);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Status event handler failed.");
        }
    }

    private static string Signature(AgentDecision decision)
    {
        var builder = new StringBuilder(decision.Summary);
        foreach (var action in decision.Actions)
        {
            builder.Append('|').Append(action.Action.Kind)
                .Append(':').Append(action.Action.Target?.RuntimeId)
                .Append(':').Append(action.Action.Text)
                .Append(':').Append(action.Action.Key)
                .Append(':').Append(action.Action.Point);
        }

        return builder.ToString();
    }
}
