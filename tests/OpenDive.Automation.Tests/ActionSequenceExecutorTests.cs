using Microsoft.Extensions.Logging.Abstractions;
using OpenDive.Automation.Actions;
using OpenDive.Automation.Execution;
using OpenDive.Automation.Safety;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Automation.Tests;

public sealed class ActionSequenceExecutorTests : IDisposable
{
    private static readonly TrackedTarget Target =
        new("1.2", "SaveButton", "Save", "Button", new ScreenRect(10, 20, 100, 30));

    private readonly FakeInputBackend _input = new();
    private readonly FakeUiAutomation _ui = new();
    private readonly FakeTargetValidator _validator = new();
    private readonly FakeConfirmationService _confirmation = new();
    private readonly RecordingObserver _observer = new();
    private readonly ExecutionController _control = new();

    private ActionSequenceExecutor CreateExecutor() => new(
        _input,
        _ui,
        _validator,
        new DefaultSafetyPolicy(new ActionRiskClassifier()),
        _confirmation,
        _control,
        _observer,
        NullLogger<ActionSequenceExecutor>.Instance);

    [Fact]
    public async Task Execute_DriveSequence_ExecutesAllStepsAndValidatesEachTarget()
    {
        var sequence = Sequence(
            CompanionMode.Drive,
            Step("invoke", AutomationAction.Invoke(Target)),
            Step("click", AutomationAction.Click(Target)));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Completed, result.Status);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(2, _validator.CallCount);
        Assert.Single(_ui.Actions);
        Assert.Contains(_input.Calls, call => call.StartsWith("Move:", StringComparison.Ordinal));
        Assert.Contains(_input.Calls, call => call.StartsWith("Click:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Execute_InvalidTarget_StopsBeforeInput()
    {
        _validator.Resolver = _ => MissingTarget();
        var sequence = Sequence(CompanionMode.Drive, Step("click", AutomationAction.Click(Target)));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Failed, result.Status);
        Assert.Equal(0, result.NextStepIndex);
        Assert.Empty(_input.Calls);
        Assert.Empty(_ui.Actions);
        Assert.Equal(ActionStepStatus.Blocked, result.Steps.Single().Status);
    }

    [Fact]
    public async Task Execute_ConfirmationDenied_DoesNotAct()
    {
        _confirmation.Result = new ConfirmationResult(ConfirmationDecision.Denied);
        var sequence = Sequence(
            CompanionMode.Drive,
            Step("move", AutomationAction.Move(new ScreenPoint(50, 60)), ActionRisk.Critical));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Denied, result.Status);
        Assert.Empty(_input.Calls);
        Assert.Single(_confirmation.Requests);
    }

    [Fact]
    public async Task Execute_DryRun_DoesNotSendInput()
    {
        var sequence = Sequence(
            CompanionMode.DryRun,
            Step("click", AutomationAction.Click(new ScreenPoint(20, 30))),
            Step("type", AutomationAction.Type("hello")));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Simulated, result.Status);
        Assert.All(result.Steps, step => Assert.Equal(ActionStepStatus.Simulated, step.Status));
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task Execute_BackgroundPhysicalAction_IsDeniedByPolicy()
    {
        var sequence = Sequence(
            CompanionMode.Background,
            Step("click", AutomationAction.Click(new ScreenPoint(20, 30))));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Denied, result.Status);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task Execute_BackgroundUiAction_UsesUiAutomationOnly()
    {
        var sequence = Sequence(
            CompanionMode.Background,
            Step("invoke", AutomationAction.Invoke(Target)));

        var result = await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(ActionSequenceStatus.Completed, result.Status);
        Assert.Single(_ui.Actions);
        Assert.Equal(UiActionKind.Invoke, _ui.Actions[0].Kind);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task Execute_TextIsChunkedIntoBatches()
    {
        var sequence = Sequence(
            CompanionMode.Drive,
            Step("type", AutomationAction.Type(new string('a', 80))));

        await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Equal(3, _input.Calls.Count(call => call.StartsWith("Type:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Execute_EmergencyStopWhilePaused_ReturnsStopped()
    {
        _control.Pause("user input");
        var sequence = Sequence(CompanionMode.Drive, Step("move", AutomationAction.Move(new ScreenPoint(1, 2))));
        var execution = CreateExecutor().ExecuteAsync(sequence, Context());
        await Task.Delay(50);

        _control.EmergencyStop("test stop");
        var result = await execution;

        Assert.Equal(ActionSequenceStatus.Stopped, result.Status);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task Execute_ResumeAfterPause_Continues()
    {
        _control.Pause("user input");
        var sequence = Sequence(CompanionMode.Drive, Step("type", AutomationAction.Type("ok")));
        var execution = CreateExecutor().ExecuteAsync(sequence, Context());
        await Task.Delay(50);
        Assert.False(execution.IsCompleted);

        _control.Resume();
        var result = await execution;

        Assert.Equal(ActionSequenceStatus.Completed, result.Status);
        Assert.Contains("Type:ok", _input.Calls);
    }

    [Fact]
    public async Task Execute_NotifiesObserver()
    {
        var sequence = Sequence(CompanionMode.Drive, Step("move", AutomationAction.Move(new ScreenPoint(1, 2))));

        await CreateExecutor().ExecuteAsync(sequence, Context());

        Assert.Contains("sequence:start", _observer.Events);
        Assert.Contains("step:start:move", _observer.Events);
        Assert.Contains("step:done:move:Completed", _observer.Events);
        Assert.Contains("sequence:done:Completed", _observer.Events);
    }

    public void Dispose() => _control.Dispose();

    private static ActionExecutionContext Context() =>
        new() { InputSettleDelay = TimeSpan.Zero };

    private static ActionStep Step(
        string id,
        AutomationAction action,
        ActionRisk risk = ActionRisk.Medium) =>
        new(id, action, $"Test {id}", risk);

    private static ActionSequence Sequence(CompanionMode mode, params ActionStep[] steps) =>
        new("sequence-1", "Test goal", mode, steps);

    private static TargetResolution ResolvedTarget()
    {
        var element = new UiElementSnapshot(
            "e0001",
            null,
            0,
            "Button",
            "Save",
            "SaveButton",
            new ScreenRect(10, 20, 100, 30),
            IsEnabled: true,
            IsOffscreen: false,
            IsPassword: false,
            Value: null,
            [],
            42,
            0,
            "1.2");
        return new TargetResolution(TargetFreshness.Fresh, element, element.Bounds, "ok");
    }

    private static TargetResolution MissingTarget() =>
        new(TargetFreshness.Missing, null, null, "gone");

    private sealed class FakeInputBackend : IInputBackend
    {
        public List<string> Calls { get; } = [];

        public Task MovePointerAsync(
            ScreenPoint point,
            InputMotionOptions options,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"Move:{point.X},{point.Y}");
            return Task.CompletedTask;
        }

        public Task ClickAsync(
            PointerButton button,
            int clickCount,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"Click:{button}:{clickCount}");
            return Task.CompletedTask;
        }

        public Task DragAsync(
            ScreenPoint start,
            ScreenPoint end,
            PointerButton button,
            InputMotionOptions options,
            CancellationToken cancellationToken = default)
        {
            Calls.Add($"Drag:{start.X},{start.Y}->{end.X},{end.Y}");
            return Task.CompletedTask;
        }

        public Task TypeTextAsync(string text, CancellationToken cancellationToken = default)
        {
            Calls.Add($"Type:{text}");
            return Task.CompletedTask;
        }

        public Task PressKeyAsync(string key, CancellationToken cancellationToken = default)
        {
            Calls.Add($"Key:{key}");
            return Task.CompletedTask;
        }

        public Task ScrollAsync(int delta, CancellationToken cancellationToken = default)
        {
            Calls.Add($"Scroll:{delta}");
            return Task.CompletedTask;
        }

        public Task ReleaseAllAsync()
        {
            Calls.Add("ReleaseAll");
            return Task.CompletedTask;
        }
    }

    private sealed class FakeTargetValidator : ITargetValidator
    {
        public Func<TrackedTarget, TargetResolution> Resolver { get; set; } = _ => ResolvedTarget();

        public int CallCount { get; private set; }

        public Task<TargetResolution> ValidateAsync(
            TrackedTarget target,
            long? expectedWindowHandle,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Resolver(target));
        }
    }

    private sealed class FakeUiAutomation : IUiAutomationService
    {
        public List<UiActionRequest> Actions { get; } = [];

        public Task<UiTreeSnapshot> CaptureAsync(
            UiCaptureOptions options,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new UiTreeSnapshot(
                DateTimeOffset.UtcNow,
                "Test window",
                42,
                "test",
                100,
                100,
                [],
                Truncated: false,
                TimedOut: false,
                HadErrors: false,
                TimeSpan.Zero));

        public Task<UiActionResult> PerformAsync(
            UiActionRequest request,
            CancellationToken cancellationToken = default)
        {
            Actions.Add(request);
            return Task.FromResult(new UiActionResult(true, "ok"));
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeConfirmationService : IConfirmationService
    {
        public ConfirmationResult Result { get; set; } = new(ConfirmationDecision.Approved);

        public List<ConfirmationRequest> Requests { get; } = [];

        public Task<ConfirmationResult> ConfirmAsync(
            ConfirmationRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(Result);
        }
    }

    private sealed class RecordingObserver : IActionObserver
    {
        public List<string> Events { get; } = [];

        public void OnSequenceStarted(ActionSequence sequence) => Events.Add("sequence:start");

        public void OnStepStarting(ActionStep step, int index) => Events.Add($"step:start:{step.Id}");

        public void OnStepCompleted(ActionStepResult result, int index) =>
            Events.Add($"step:done:{result.StepId}:{result.Status}");

        public void OnSequenceCompleted(ActionSequenceResult result) =>
            Events.Add($"sequence:done:{result.Status}");
    }
}
