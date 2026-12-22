using Microsoft.Extensions.Logging.Abstractions;
using OpenDive.Agent.Decisions;
using OpenDive.Agent.Loop;
using OpenDive.Agent.Prompting;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Tests;

public sealed class AgentLoopTests
{
    private readonly FakeObservations _observations = new();
    private readonly FakeProvider _provider = new();
    private readonly FakeExecutor _executor = new();
    private readonly FakeVerifier _verifier = new();
    private readonly FakeFastCommands _fast = new();
    private readonly FakeClock _clock = new();

    [Fact]
    public async Task RunAsync_FastPathHandled_SkipsProvider()
    {
        _fast.Result = FastCommandResult.Ok("Öffne Firefox.");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Öffne Firefox"), Configuration());

        Assert.Equal(AgentSessionOutcome.FastPath, result.Outcome);
        Assert.Empty(_provider.Requests);
        Assert.Equal(0, _observations.CaptureCount);
    }

    [Fact]
    public async Task RunAsync_FastPathDisabled_UsesProvider()
    {
        _fast.Result = FastCommandResult.Ok("Öffne Firefox.");
        _provider.Responses.Enqueue("""{ "summary": "Antwort", "done": true, "finalAnswer": "Fertig" }""");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Öffne Firefox"), Configuration(enableFastPath: false));

        Assert.Equal(AgentSessionOutcome.Completed, result.Outcome);
        Assert.Single(_provider.Requests);
        Assert.Equal(0, _fast.Calls);
    }

    [Fact]
    public async Task RunAsync_QuestionOnly_ReturnsNeedsUser()
    {
        _provider.Responses.Enqueue("""{ "summary": "Frage", "question": "Welche Datei?" }""");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Öffne Datei"), Configuration());

        Assert.Equal(AgentSessionOutcome.NeedsUser, result.Outcome);
        Assert.Equal("Welche Datei?", result.FinalAnswer);
    }

    [Fact]
    public async Task RunAsync_DoneWithoutActions_Completes()
    {
        _provider.Responses.Enqueue("""{ "summary": "Antwort", "done": true, "finalAnswer": "42" }""");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Was ist die Antwort?"), Configuration());

        Assert.Equal(AgentSessionOutcome.Completed, result.Outcome);
        Assert.Equal("42", result.FinalAnswer);
        Assert.Empty(_executor.Sequences);
    }

    [Fact]
    public async Task RunAsync_DoneAfterActionsWithoutVerification_IsUnverified()
    {
        _provider.Responses.Enqueue("""
            {
              "summary": "Erster Schritt",
              "actions": [ { "kind": "presskey", "key": "Enter" } ],
              "verification": { "kind": "ActionSequenceChanged" }
            }
            """);
        for (var turn = 1; turn <= 3; turn++)
        {
            _provider.Responses.Enqueue($$"""
                { "summary": "Abschluss {{turn}}", "done": true, "finalAnswer": "fertig" }
                """);
        }

        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        var loop = CreateLoop();
        var result = await loop.RunAsync(Options("Speichern"), Configuration());

        Assert.Equal(AgentSessionOutcome.Unverified, result.Outcome);
        Assert.Single(_executor.Sequences);
    }

    [Fact]
    public async Task RunAsync_FailedVerificationThenSuccess_Completes()
    {
        _provider.Responses.Enqueue("""
            {
              "summary": "Eingabe",
              "actions": [ { "kind": "type", "text": "Meier" } ],
              "verification": { "kind": "TextAppears", "expectedText": "Meier", "timeoutMs": 100 }
            }
            """);
        _provider.Responses.Enqueue("""
            {
              "summary": "Speichern",
              "actions": [ { "kind": "presskey", "key": "Enter" } ],
              "done": true,
              "verification": { "kind": "TextAppears", "expectedText": "Gespeichert" }
            }
            """);
        _verifier.Fallback = specification => specification.ExpectedText == "Meier"
            ? new AgentVerification(specification.Kind, false, "Text fehlt", "Meier", null)
            : new AgentVerification(specification.Kind, true, "Text sichtbar", "Gespeichert", "Gespeichert");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Speichern"), Configuration());

        Assert.Equal(AgentSessionOutcome.Completed, result.Outcome);
        Assert.Equal(2, _executor.Sequences.Count);
        Assert.Contains("PREVIOUS VERIFICATION FAILED", _provider.Requests[1].Messages[1].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_RepeatedIdenticalDecision_FailsAsStuck()
    {
        for (var turn = 0; turn < 4; turn++)
        {
            _provider.Responses.Enqueue("""
                {
                  "summary": "Immer gleich",
                  "actions": [ { "kind": "presskey", "key": "Tab" } ],
                  "verification": { "kind": "ActionSequenceChanged" }
                }
                """);
        }

        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Weiter"), Configuration());

        Assert.Equal(AgentSessionOutcome.Failed, result.Outcome);
        Assert.Contains("wiederholt", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RunAsync_ProviderError_ReturnsFailed()
    {
        _provider.Error = new HttpRequestException("offline");
        var loop = CreateLoop();

        var result = await loop.RunAsync(Options("Ziel"), Configuration());

        Assert.Equal(AgentSessionOutcome.Failed, result.Outcome);
        Assert.Contains("offline", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_MaxDurationExceeded_Fails()
    {
        _provider.Responses.Enqueue("""
            {
              "summary": "Warten",
              "actions": [ { "kind": "wait", "delayMs": 10 } ],
              "verification": { "kind": "ActionSequenceChanged" }
            }
            """);
        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        _provider.OnComplete = () => _clock.UtcNow = _clock.UtcNow.AddMinutes(2);
        var loop = CreateLoop(_clock);

        var result = await loop.RunAsync(
            Options("Ziel") with { MaxDuration = TimeSpan.FromMinutes(1) },
            Configuration());

        Assert.Equal(AgentSessionOutcome.Failed, result.Outcome);
        Assert.Contains("Maximale Dauer", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendUserInstruction_KeepsOriginalGoalAndReachesNextPrompt()
    {
        _provider.Responses.Enqueue("""
            {
              "summary": "Erster Schritt",
              "actions": [ { "kind": "presskey", "key": "Tab" } ],
              "verification": { "kind": "ActionSequenceChanged" }
            }
            """);
        _provider.Responses.Enqueue("""
            {
              "summary": "Antwort",
              "done": true,
              "finalAnswer": "Fertig",
              "verification": { "kind": "UiTreeChanged" }
            }
            """);
        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        _provider.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loop = CreateLoop();

        var run = loop.RunAsync(Options("Öffne die Datei"), Configuration());
        await WaitUntilAsync(() => _provider.Requests.Count == 1);
        loop.SendUserInstruction("Nimm die zweite Datei");
        _provider.Hold?.TrySetResult();
        var result = await run;

        Assert.Equal(AgentSessionOutcome.Completed, result.Outcome);
        Assert.Equal("Öffne die Datei", loop.Context?.OriginalGoal);
        Assert.Contains(
            "Nimm die zweite Datei",
            _provider.Requests[1].Messages[1].Content,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwitchProvider_IsUsedForTheNextTurn()
    {
        _provider.Responses.Enqueue("""
            {
              "summary": "Erster Schritt",
              "actions": [ { "kind": "presskey", "key": "Tab" } ],
              "verification": { "kind": "ActionSequenceChanged" }
            }
            """);
        _verifier.Results.Enqueue(Verification(verified: true, "ok"));
        var replacement = new FakeProvider();
        replacement.Responses.Enqueue("""
            {
              "summary": "Antwort",
              "done": true,
              "finalAnswer": "Neu",
              "verification": { "kind": "UiTreeChanged" }
            }
            """);
        _provider.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loop = CreateLoop();

        var run = loop.RunAsync(Options("Ziel"), Configuration());
        await WaitUntilAsync(() => _provider.Requests.Count == 1);
        loop.SwitchProvider(replacement);
        _provider.Hold?.TrySetResult();
        var result = await run;

        Assert.Equal(AgentSessionOutcome.Completed, result.Outcome);
        Assert.Single(replacement.Requests);
    }

    private AgentLoop CreateLoop(IAgentClock? clock = null) =>
        new(
            _observations,
            _provider,
            _executor,
            _verifier,
            _fast,
            new AgentDecisionParser(),
            new AgentPromptBuilder(),
            NullLogger<AgentLoop>.Instance,
            clock);

    private static AgentSessionOptions Options(string goal) =>
        new() { Goal = goal, Mode = CompanionMode.Drive, MaxTurns = 8, MaxActions = 20 };

    private static AgentLoopConfiguration Configuration(bool enableFastPath = true) =>
        new() { EnableFastPath = enableFastPath, ModelId = "fake-model" };

    private static AgentVerification Verification(bool verified, string reason) =>
        new(VerificationKind.ActionSequenceChanged, verified, reason, "expected", "actual");

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        throw new TimeoutException("Condition was not reached.");
    }

    private sealed class FakeObservations : IAgentObservationSource
    {
        public int CaptureCount { get; private set; }

        public Task<ScreenObservation> CaptureAsync(
            bool agentIsActing,
            CancellationToken cancellationToken = default)
        {
            CaptureCount++;
            return Task.FromResult(TestData.Observation());
        }
    }

    private sealed class FakeProvider : IVisionLanguageProvider
    {
        public Queue<string> Responses { get; } = new();

        public List<ProviderRequest> Requests { get; } = [];

        public Exception? Error { get; set; }

        public Action? OnComplete { get; set; }

        public TaskCompletionSource? Hold { get; set; }

        public AgentProviderKind Kind => AgentProviderKind.Ollama;

        public string ProviderId => "fake";

        public async Task<ProviderCompletion> CompleteAsync(
            ProviderRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            if (Hold is { } hold)
            {
                await hold.Task.ConfigureAwait(false);
            }

            if (Error is not null)
            {
                throw Error;
            }

            OnComplete?.Invoke();
            var text = Responses.Count > 0
                ? Responses.Dequeue()
                : """{ "summary": "leer", "done": true, "finalAnswer": "leer" }""";
            return new ProviderCompletion(text, "fake");
        }
    }

    private sealed class FakeExecutor : IActionExecutor
    {
        public List<ActionSequence> Sequences { get; } = [];

        public Task<ActionSequenceResult> ExecuteAsync(
            ActionSequence sequence,
            ActionExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            Sequences.Add(sequence);
            return Task.FromResult(TestData.SequenceResult());
        }
    }

    private sealed class FakeVerifier : IOutcomeVerifier
    {
        public Queue<AgentVerification> Results { get; } = new();

        public Func<AgentVerificationSpec, AgentVerification>? Fallback { get; set; }

        public Task<AgentVerification> VerifyAsync(
            AgentVerificationSpec specification,
            ScreenObservation before,
            ScreenObservation after,
            ActionSequenceResult sequenceResult,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Results.Count > 0
                ? Results.Dequeue()
                : Fallback?.Invoke(specification)
                    ?? new AgentVerification(specification.Kind, true, "standardmäßig verifiziert", null, null));
    }

    private sealed class FakeFastCommands : IFastCommandHandler
    {
        public FastCommandResult Result { get; set; } = FastCommandResult.NotHandled;

        public int Calls { get; private set; }

        public Task<FastCommandResult> TryHandleAsync(
            string input,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeClock : IAgentClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
    }
}
