using OpenDive.Core.Automation;

namespace OpenDive.Core.Tests;

public sealed class CompositeActionObserverTests
{
    [Fact]
    public void FansOutAllEvents()
    {
        var first = new RecordingObserver();
        var second = new RecordingObserver();
        var composite = new CompositeActionObserver([first, second]);
        var step = Step();
        var sequence = new ActionSequence("seq", "goal", CompanionMode.Drive, [step]);

        composite.OnSequenceStarted(sequence);
        composite.OnStepStarting(step, 0);
        composite.OnStepCompleted(new ActionStepResult(step.Id, ActionStepStatus.Completed, "ok", TimeSpan.Zero), 0);
        composite.OnSequenceCompleted(new ActionSequenceResult("seq", ActionSequenceStatus.Completed, [], 1, false, "done"));

        Assert.Equal(["start", "step:0", "done:0", "end"], first.Events);
        Assert.Equal(first.Events, second.Events);
    }

    [Fact]
    public void OneFailingObserver_DoesNotStopTheOthersAndReportsError()
    {
        var failing = new ThrowingObserver();
        var recording = new RecordingObserver();
        Exception? reported = null;
        var composite = new CompositeActionObserver([failing, recording], exception => reported = exception);
        var sequence = new ActionSequence("seq", "goal", CompanionMode.Drive, [Step()]);

        composite.OnSequenceStarted(sequence);

        Assert.NotNull(reported);
        Assert.Equal(["start"], recording.Events);
    }

    [Fact]
    public void Constructor_RejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => new CompositeActionObserver(null!));

    private static ActionStep Step() =>
        new("step", AutomationAction.Wait(1), "Wait");

    private sealed class RecordingObserver : IActionObserver
    {
        public List<string> Events { get; } = [];

        public void OnSequenceStarted(ActionSequence sequence) => Events.Add("start");

        public void OnStepStarting(ActionStep step, int index) => Events.Add($"step:{index}");

        public void OnStepCompleted(ActionStepResult result, int index) => Events.Add($"done:{index}");

        public void OnSequenceCompleted(ActionSequenceResult result) => Events.Add("end");
    }

    private sealed class ThrowingObserver : IActionObserver
    {
        public void OnSequenceStarted(ActionSequence sequence) => throw new InvalidOperationException("boom");

        public void OnStepStarting(ActionStep step, int index) => throw new InvalidOperationException("boom");

        public void OnStepCompleted(ActionStepResult result, int index) => throw new InvalidOperationException("boom");

        public void OnSequenceCompleted(ActionSequenceResult result) => throw new InvalidOperationException("boom");
    }
}
