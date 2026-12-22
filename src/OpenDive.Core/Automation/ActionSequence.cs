using OpenDive.Core.Display;

namespace OpenDive.Core.Automation;

public enum AutomationActionKind
{
    MovePointer,
    Click,
    DoubleClick,
    Drag,
    TypeText,
    PressKey,
    Scroll,
    FocusElement,
    InvokeElement,
    SetValue,
    ToggleElement,
    SelectElement,
    Wait,
}

public enum PointerButton
{
    Left,
    Right,
    Middle,
}

/// <summary>
/// One low-level action. Required fields depend on <see cref="Kind"/> and are checked
/// by <see cref="Validate"/> before a sequence is accepted.
/// </summary>
public sealed record AutomationAction
{
    public required AutomationActionKind Kind { get; init; }

    public ScreenPoint? Point { get; init; }

    public ScreenPoint? EndPoint { get; init; }

    public PointerButton Button { get; init; } = PointerButton.Left;

    public string? Text { get; init; }

    public string? Key { get; init; }

    public int ScrollDelta { get; init; }

    public int DelayMilliseconds { get; init; }

    public TrackedTarget? Target { get; init; }

    public string? Value { get; init; }

    public void Validate()
    {
        switch (Kind)
        {
            case AutomationActionKind.MovePointer when Point is null:
                throw new ArgumentException("MovePointer requires a point.");
            case AutomationActionKind.Click or AutomationActionKind.DoubleClick
                when Point is null && Target is null:
                throw new ArgumentException($"{Kind} requires a point or a target.");
            case AutomationActionKind.Drag when Point is null || EndPoint is null:
                throw new ArgumentException("Drag requires a start and an end point.");
            case AutomationActionKind.TypeText when string.IsNullOrEmpty(Text):
                throw new ArgumentException("TypeText requires non-empty text.");
            case AutomationActionKind.PressKey when string.IsNullOrWhiteSpace(Key):
                throw new ArgumentException("PressKey requires a key.");
            case AutomationActionKind.Scroll when ScrollDelta == 0:
                throw new ArgumentException("Scroll requires a non-zero delta.");
            case AutomationActionKind.FocusElement
                or AutomationActionKind.InvokeElement
                or AutomationActionKind.ToggleElement
                or AutomationActionKind.SelectElement
                when Target is null:
                throw new ArgumentException($"{Kind} requires a target.");
            case AutomationActionKind.SetValue when Target is null || Value is null:
                throw new ArgumentException("SetValue requires a target and a value.");
            case AutomationActionKind.Wait when DelayMilliseconds <= 0:
                throw new ArgumentException("Wait requires a positive delay.");
        }
    }

    public static AutomationAction Move(ScreenPoint point) =>
        new() { Kind = AutomationActionKind.MovePointer, Point = point };

    public static AutomationAction Click(ScreenPoint point, PointerButton button = PointerButton.Left) =>
        new() { Kind = AutomationActionKind.Click, Point = point, Button = button };

    public static AutomationAction Click(TrackedTarget target, PointerButton button = PointerButton.Left) =>
        new() { Kind = AutomationActionKind.Click, Target = target, Button = button };

    public static AutomationAction Type(string text) =>
        new() { Kind = AutomationActionKind.TypeText, Text = text };

    public static AutomationAction PressKey(string key) =>
        new() { Kind = AutomationActionKind.PressKey, Key = key };

    public static AutomationAction Invoke(TrackedTarget target) =>
        new() { Kind = AutomationActionKind.InvokeElement, Target = target };

    public static AutomationAction SetValue(TrackedTarget target, string value) =>
        new() { Kind = AutomationActionKind.SetValue, Target = target, Value = value };

    public static AutomationAction Wait(int milliseconds) =>
        new() { Kind = AutomationActionKind.Wait, DelayMilliseconds = milliseconds };
}

public sealed record ActionStep(
    string Id,
    AutomationAction Action,
    string Description,
    ActionRisk RiskHint = ActionRisk.Medium,
    string? ExpectedOutcome = null,
    bool RequiresTargetValidation = true)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new ArgumentException("An action step needs an id.", nameof(Id));
        }

        ArgumentNullException.ThrowIfNull(Action);
        if (string.IsNullOrWhiteSpace(Description))
        {
            throw new ArgumentException("An action step needs a description.", nameof(Description));
        }

        Action.Validate();
    }
}

public sealed record ActionSequence(
    string Id,
    string Goal,
    CompanionMode Mode,
    IReadOnlyList<ActionStep> Steps,
    long? TargetWindowHandle = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new ArgumentException("A sequence needs an id.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Goal))
        {
            throw new ArgumentException("A sequence needs a goal.", nameof(Goal));
        }

        if (Steps.Count == 0)
        {
            throw new ArgumentException("A sequence needs at least one step.", nameof(Steps));
        }

        if (Steps.Select(step => step.Id).Distinct(StringComparer.Ordinal).Count() != Steps.Count)
        {
            throw new ArgumentException("Step ids must be unique.", nameof(Steps));
        }

        foreach (var step in Steps)
        {
            step.Validate();
        }
    }
}

public sealed record ActionExecutionContext
{
    public InputSpeedProfile Speed { get; init; } = InputSpeedProfile.Balanced;

    public bool HumanizeMovement { get; init; } = true;

    public bool AllowPhysicalFallback { get; init; } = true;

    public int StartStepIndex { get; init; }

    /// <summary>
    /// Time allowed for the target application to drain queued input before a
    /// dependent step starts. SendInput itself only queues the events.
    /// </summary>
    public TimeSpan InputSettleDelay { get; init; } = TimeSpan.FromMilliseconds(100);
}

public enum ActionStepStatus
{
    Completed,
    Simulated,
    Guided,
    Denied,
    Blocked,
    Failed,
    Paused,
    Cancelled,
    Skipped,
}

public sealed record ActionStepResult(
    string StepId,
    ActionStepStatus Status,
    string Message,
    TimeSpan Duration,
    TargetResolution? Target = null);

public enum ActionSequenceStatus
{
    Completed,
    Simulated,
    Guided,
    Paused,
    Stopped,
    Failed,
    Denied,
}

public sealed record ActionSequenceResult(
    string SequenceId,
    ActionSequenceStatus Status,
    IReadOnlyList<ActionStepResult> Steps,
    int NextStepIndex,
    bool CanResume,
    string Message);

public interface IActionExecutor
{
    Task<ActionSequenceResult> ExecuteAsync(
        ActionSequence sequence,
        ActionExecutionContext context,
        CancellationToken cancellationToken = default);
}

public interface IActionObserver
{
    void OnSequenceStarted(ActionSequence sequence);

    void OnStepStarting(ActionStep step, int index);

    void OnStepCompleted(ActionStepResult result, int index);

    void OnSequenceCompleted(ActionSequenceResult result);
}
