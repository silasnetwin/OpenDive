using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Automation.Actions;

/// <summary>
/// Executes a validated action sequence step by step. Every targeted step is
/// re-resolved before use, and every step passes through the safety policy.
/// </summary>
public sealed class ActionSequenceExecutor : IActionExecutor
{
    private const int TextChunkSize = 32;

    private readonly IInputBackend _input;
    private readonly IUiAutomationService _uiAutomation;
    private readonly ITargetValidator _targetValidator;
    private readonly ISafetyPolicy _safetyPolicy;
    private readonly IConfirmationService _confirmationService;
    private readonly IExecutionControl _executionControl;
    private readonly IActionObserver _observer;
    private readonly ILogger<ActionSequenceExecutor> _logger;

    public ActionSequenceExecutor(
        IInputBackend input,
        IUiAutomationService uiAutomation,
        ITargetValidator targetValidator,
        ISafetyPolicy safetyPolicy,
        IConfirmationService confirmationService,
        IExecutionControl executionControl,
        IActionObserver observer,
        ILogger<ActionSequenceExecutor> logger)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _uiAutomation = uiAutomation ?? throw new ArgumentNullException(nameof(uiAutomation));
        _targetValidator = targetValidator ?? throw new ArgumentNullException(nameof(targetValidator));
        _safetyPolicy = safetyPolicy ?? throw new ArgumentNullException(nameof(safetyPolicy));
        _confirmationService = confirmationService ?? throw new ArgumentNullException(nameof(confirmationService));
        _executionControl = executionControl ?? throw new ArgumentNullException(nameof(executionControl));
        _observer = observer ?? throw new ArgumentNullException(nameof(observer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ActionSequenceResult> ExecuteAsync(
        ActionSequence sequence,
        ActionExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(context);
        sequence.Validate();
        if (context.StartStepIndex < 0 || context.StartStepIndex > sequence.Steps.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(context), "StartStepIndex is outside the sequence.");
        }

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _executionControl.EmergencyToken);
        var token = linkedCancellation.Token;
        var motion = new InputMotionOptions(context.Speed, context.HumanizeMovement);
        var results = new List<ActionStepResult>();
        var physicalInputUsed = false;
        var currentIndex = context.StartStepIndex;

        Notify(() => _observer.OnSequenceStarted(sequence));
        try
        {
            for (; currentIndex < sequence.Steps.Count; currentIndex++)
            {
                var step = sequence.Steps[currentIndex];
                await _executionControl.WaitWhilePausedAsync(token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                Notify(() => _observer.OnStepStarting(step, currentIndex));
                var stopwatch = Stopwatch.StartNew();
                TargetResolution? target = null;

                if (step.Action.Target is not null && step.RequiresTargetValidation)
                {
                    target = await _targetValidator.ValidateAsync(
                        step.Action.Target,
                        sequence.TargetWindowHandle,
                        token).ConfigureAwait(false);
                    if (!target.IsUsable)
                    {
                        return FinishFailure(
                            sequence,
                            results,
                            currentIndex,
                            new ActionStepResult(
                                step.Id,
                                ActionStepStatus.Blocked,
                                $"Target validation failed: {target.Message}",
                                stopwatch.Elapsed,
                                target),
                            ActionSequenceStatus.Failed,
                            "The target changed or disappeared. A fresh observation is required.");
                    }
                }

                var decision = _safetyPolicy.Evaluate(
                    new ActionEvaluationContext(sequence, step, context, target));
                if (decision.Verdict == SafetyVerdict.Deny)
                {
                    return FinishFailure(
                        sequence,
                        results,
                        currentIndex,
                        new ActionStepResult(
                            step.Id,
                            ActionStepStatus.Denied,
                            decision.Reason,
                            stopwatch.Elapsed,
                            target),
                        ActionSequenceStatus.Denied,
                        decision.Reason);
                }

                if (decision.Verdict == SafetyVerdict.RequireConfirmation)
                {
                    ConfirmationResult confirmation;
                    try
                    {
                        confirmation = await _confirmationService.ConfirmAsync(
                            CreateConfirmationRequest(sequence, step, target, decision),
                            token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "Confirmation service failed.");
                        confirmation = new ConfirmationResult(
                            ConfirmationDecision.Cancelled,
                            exception.Message);
                    }

                    if (!confirmation.IsApproved)
                    {
                        return FinishFailure(
                            sequence,
                            results,
                            currentIndex,
                            new ActionStepResult(
                                step.Id,
                                ActionStepStatus.Denied,
                                $"Confirmation was not granted ({confirmation.Decision}).",
                                stopwatch.Elapsed,
                                target),
                            ActionSequenceStatus.Denied,
                            "The action was not confirmed.");
                    }
                }

                if (sequence.Mode is CompanionMode.DryRun or CompanionMode.Guide)
                {
                    var observationResult = new ActionStepResult(
                        step.Id,
                        sequence.Mode == CompanionMode.DryRun
                            ? ActionStepStatus.Simulated
                            : ActionStepStatus.Guided,
                        sequence.Mode == CompanionMode.DryRun
                            ? "Simulated; no input was sent."
                            : "Guide annotation only; no input was sent.",
                        stopwatch.Elapsed,
                        target);
                    results.Add(observationResult);
                    Notify(() => _observer.OnStepCompleted(observationResult, currentIndex));
                    continue;
                }

                if (UsesPhysicalInput(step.Action.Kind))
                {
                    physicalInputUsed = true;
                }

                try
                {
                    await ExecuteStepAsync(
                        step,
                        target,
                        sequence,
                        motion,
                        context.InputSettleDelay,
                        token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Action step {StepId} failed.", step.Id);
                    return FinishFailure(
                        sequence,
                        results,
                        currentIndex,
                        new ActionStepResult(
                            step.Id,
                            ActionStepStatus.Failed,
                            exception.Message,
                            stopwatch.Elapsed,
                            target),
                        ActionSequenceStatus.Failed,
                        "The action failed. Check the current UI state before retrying.");
                }

                var completed = new ActionStepResult(
                    step.Id,
                    ActionStepStatus.Completed,
                    "Completed.",
                    stopwatch.Elapsed,
                    target);
                results.Add(completed);
                Notify(() => _observer.OnStepCompleted(completed, currentIndex));
            }

            var status = sequence.Mode switch
            {
                CompanionMode.DryRun => ActionSequenceStatus.Simulated,
                CompanionMode.Guide => ActionSequenceStatus.Guided,
                _ => ActionSequenceStatus.Completed,
            };
            var final = new ActionSequenceResult(
                sequence.Id,
                status,
                results,
                sequence.Steps.Count,
                CanResume: false,
                status switch
                {
                    ActionSequenceStatus.Simulated => "Sequence simulated.",
                    ActionSequenceStatus.Guided => "Guide annotations completed.",
                    _ => "Sequence completed.",
                });
            Notify(() => _observer.OnSequenceCompleted(final));
            return final;
        }
        catch (OperationCanceledException)
        {
            var emergency = _executionControl.EmergencyToken.IsCancellationRequested;
            var message = emergency
                ? $"Emergency stop: {_executionControl.EmergencyReason ?? "stopped by user"}"
                : "Sequence cancelled.";
            var current = currentIndex < sequence.Steps.Count
                ? new ActionStepResult(
                    sequence.Steps[currentIndex].Id,
                    ActionStepStatus.Cancelled,
                    message,
                    TimeSpan.Zero)
                : null;
            if (current is not null)
            {
                results.Add(current);
                Notify(() => _observer.OnStepCompleted(current, currentIndex));
            }

            var stopped = new ActionSequenceResult(
                sequence.Id,
                ActionSequenceStatus.Stopped,
                results,
                currentIndex,
                CanResume: false,
                message);
            Notify(() => _observer.OnSequenceCompleted(stopped));
            return stopped;
        }
        finally
        {
            if (physicalInputUsed)
            {
                await _input.ReleaseAllAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task ExecuteStepAsync(
        ActionStep step,
        TargetResolution? target,
        ActionSequence sequence,
        InputMotionOptions motion,
        TimeSpan settleDelay,
        CancellationToken cancellationToken)
    {
        var action = step.Action;
        switch (action.Kind)
        {
            case AutomationActionKind.MovePointer:
                await _input.MovePointerAsync(action.Point!.Value, motion, cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.Click:
            case AutomationActionKind.DoubleClick:
                var clickPoint = ResolvePoint(action, target);
                await _input.MovePointerAsync(clickPoint, motion, cancellationToken).ConfigureAwait(false);
                await _input.ClickAsync(
                    action.Button,
                    action.Kind == AutomationActionKind.DoubleClick ? 2 : 1,
                    cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.Drag:
                await _input.DragAsync(
                    action.Point!.Value,
                    action.EndPoint!.Value,
                    action.Button,
                    motion,
                    cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.TypeText:
                foreach (var chunk in Chunk(action.Text!, TextChunkSize))
                {
                    await _executionControl.WaitWhilePausedAsync(cancellationToken).ConfigureAwait(false);
                    await _input.TypeTextAsync(chunk, cancellationToken).ConfigureAwait(false);
                    if (settleDelay > TimeSpan.Zero)
                    {
                        await Task.Delay(settleDelay, cancellationToken).ConfigureAwait(false);
                    }
                }

                break;
            case AutomationActionKind.PressKey:
                await _input.PressKeyAsync(action.Key!, cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.Scroll:
                await _input.ScrollAsync(action.ScrollDelta, cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.Wait:
                await Task.Delay(action.DelayMilliseconds, cancellationToken).ConfigureAwait(false);
                break;
            case AutomationActionKind.FocusElement:
            case AutomationActionKind.InvokeElement:
            case AutomationActionKind.SetValue:
            case AutomationActionKind.ToggleElement:
            case AutomationActionKind.SelectElement:
                await PerformUiActionAsync(action, target, sequence, cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw new InvalidOperationException($"Unsupported action kind '{action.Kind}'.");
        }

        if (settleDelay > TimeSpan.Zero
            && action.Kind is not AutomationActionKind.TypeText
            and not AutomationActionKind.Wait)
        {
            await Task.Delay(settleDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task PerformUiActionAsync(
        AutomationAction action,
        TargetResolution? target,
        ActionSequence sequence,
        CancellationToken cancellationToken)
    {
        var element = target?.Element
            ?? throw new InvalidOperationException("UI action has no validated target element.");
        var runtimeId = element.RuntimeId
            ?? throw new InvalidOperationException("UI action target has no runtime id.");
        var kind = action.Kind switch
        {
            AutomationActionKind.FocusElement => UiActionKind.Focus,
            AutomationActionKind.InvokeElement => UiActionKind.Invoke,
            AutomationActionKind.SetValue => UiActionKind.SetValue,
            AutomationActionKind.ToggleElement => UiActionKind.Toggle,
            AutomationActionKind.SelectElement => UiActionKind.Select,
            _ => throw new InvalidOperationException($"'{action.Kind}' is not a UI action."),
        };
        var result = await _uiAutomation.PerformAsync(
            new UiActionRequest(runtimeId, kind, action.Value, sequence.TargetWindowHandle),
            cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Message);
        }
    }

    private static ScreenPoint ResolvePoint(AutomationAction action, TargetResolution? target)
    {
        if (action.Point is { } point)
        {
            return point;
        }

        var bounds = target?.Bounds ?? target?.Element?.Bounds ?? action.Target?.LastBounds
            ?? throw new InvalidOperationException("The action has neither a point nor a usable target.");
        return new ScreenPoint(
            bounds.X + (bounds.Width / 2),
            bounds.Y + (bounds.Height / 2));
    }

    private static ConfirmationRequest CreateConfirmationRequest(
        ActionSequence sequence,
        ActionStep step,
        TargetResolution? target,
        SafetyDecision decision)
    {
        var targetDescription = target?.Element is { } element
            ? $"{element.ControlType} '{element.Name}' bei {element.Bounds.X},{element.Bounds.Y}"
            : step.Action.Target is { } tracked
                ? $"{tracked.ControlType} '{tracked.Name}'"
                : step.Action.Point is { } point
                    ? $"Bildschirmposition {point.X},{point.Y}"
                    : null;
        return new ConfirmationRequest(
            "OpenDive – Bestätigung",
            step.Description,
            $"Aktion: {step.Action.Kind}\nModus: {sequence.Mode}\nRisiko: {decision.Risk}\nGrund: {decision.Reason}",
            decision.Risk,
            targetDescription,
            TimeSpan.FromSeconds(30));
    }

    private ActionSequenceResult FinishFailure(
        ActionSequence sequence,
        List<ActionStepResult> results,
        int index,
        ActionStepResult stepResult,
        ActionSequenceStatus status,
        string message)
    {
        results.Add(stepResult);
        Notify(() => _observer.OnStepCompleted(stepResult, index));
        var final = new ActionSequenceResult(
            sequence.Id,
            status,
            results,
            index,
            CanResume: false,
            message);
        Notify(() => _observer.OnSequenceCompleted(final));
        return final;
    }

    private static bool UsesPhysicalInput(AutomationActionKind kind) =>
        kind is AutomationActionKind.MovePointer
            or AutomationActionKind.Click
            or AutomationActionKind.DoubleClick
            or AutomationActionKind.Drag
            or AutomationActionKind.TypeText
            or AutomationActionKind.PressKey
            or AutomationActionKind.Scroll;

    private static IEnumerable<string> Chunk(string text, int size)
    {
        for (var index = 0; index < text.Length; index += size)
        {
            yield return text.Substring(index, Math.Min(size, text.Length - index));
        }
    }

    private void Notify(Action notification)
    {
        try
        {
            notification();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Action observer threw an exception.");
        }
    }
}
