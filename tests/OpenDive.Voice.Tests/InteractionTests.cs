using OpenDive.Core.Automation;
using OpenDive.Core.Voice;
using OpenDive.Voice.Interaction;

namespace OpenDive.Voice.Tests;

public sealed class InteractionTests
{
    [Fact]
    public void IntentBuffer_PartialsReplaceAndFinalsAppend()
    {
        var buffer = new IntentBuffer();

        buffer.Append("öffne");
        buffer.Append("öffne die datei");
        buffer.Append("öffne");
        buffer.Append("und speichere sie");

        Assert.Equal("öffne die datei und speichere sie", buffer.Current);
    }

    [Fact]
    public void IntentBuffer_CommitKeepsHistoryForMultiStepReferences()
    {
        var buffer = new IntentBuffer();
        buffer.Append("merke dir den Wert 42");
        Assert.Equal("merke dir den Wert 42", buffer.Commit());
        buffer.Append("trage 42 in das Feld ein");

        Assert.Single(buffer.Committed);
        Assert.Contains("42", buffer.FullIntent, StringComparison.Ordinal);
        Assert.Equal("trage 42 in das Feld ein", buffer.Current);
    }

    [Fact]
    public void IntentBuffer_IgnoresEmptyAndNormalizesWhitespace()
    {
        var buffer = new IntentBuffer();

        Assert.False(buffer.Append("   "));
        buffer.Append("  hallo   welt ");

        Assert.Equal("hallo welt", buffer.Current);
    }

    [Fact]
    public void EchoGuard_SuppressesSimilarTranscript()
    {
        var now = DateTimeOffset.UnixEpoch;
        var guard = new EchoGuard();
        guard.OnSpeechStarted("Hallo ich bin OpenDive", TimeSpan.FromSeconds(2), now);

        Assert.True(guard.Suppresses("Hallo ich bin OpenDive", now));
        Assert.True(guard.Suppresses("Hallo ich bin", now));
        Assert.False(guard.Suppresses("Öffne Firefox", now));
    }

    [Fact]
    public void EchoGuard_StrongMatchIsSuppressedEvenAfterCooldown()
    {
        var now = DateTimeOffset.UnixEpoch;
        var guard = new EchoGuard(cooldown: TimeSpan.FromMilliseconds(100));
        guard.OnSpeechStarted("Hallo ich bin OpenDive", TimeSpan.FromSeconds(1), now);

        Assert.True(guard.Suppresses("Hallo ich bin OpenDive", now.AddSeconds(10)));
    }

    [Fact]
    public void EchoGuard_CooldownAllowsWeakMismatchAfterTimeout()
    {
        var now = DateTimeOffset.UnixEpoch;
        var guard = new EchoGuard(cooldown: TimeSpan.FromMilliseconds(100));
        guard.OnSpeechStarted("Hallo ich bin OpenDive", TimeSpan.FromSeconds(1), now);

        Assert.False(guard.Suppresses("OpenDive", now.AddSeconds(5)));
    }

    [Fact]
    public void BargeIn_OnlyReactsWhileAgentIsActive()
    {
        var execution = new FakeExecutionControl();
        var synthesizer = new FakeSynthesizer();
        var controller = new BargeInController(execution, synthesizer);

        Assert.False(controller.OnSpeechStarted(DateTimeOffset.UtcNow));
        Assert.False(execution.IsPaused);
        Assert.Equal(0, synthesizer.StopCalls);
    }

    [Fact]
    public void BargeIn_PausesStopsTtsAndReportsReactionBelow200ms()
    {
        var now = DateTimeOffset.UnixEpoch.AddMinutes(5);
        var execution = new FakeExecutionControl();
        var synthesizer = new FakeSynthesizer();
        var controller = new BargeInController(execution, synthesizer, () => now)
        {
            AgentIsActive = true,
        };
        BargeInEventArgs? raised = null;
        controller.Triggered += (_, args) => raised = args;

        var reacted = controller.OnSpeechStarted(now - TimeSpan.FromMilliseconds(150));

        Assert.True(reacted);
        Assert.True(execution.IsPaused);
        Assert.Equal("Spracheingabe (Barge-in)", execution.PauseReason);
        Assert.Equal(1, synthesizer.StopCalls);
        Assert.NotNull(raised);
        Assert.True(raised.Reaction < TimeSpan.FromMilliseconds(200));
        Assert.Equal(TimeSpan.FromMilliseconds(150), raised.Reaction);
    }

    [Fact]
    public void BargeIn_IsIdempotentUntilResumed()
    {
        var execution = new FakeExecutionControl();
        var controller = new BargeInController(execution)
        {
            AgentIsActive = true,
        };

        Assert.True(controller.OnSpeechStarted(DateTimeOffset.UtcNow));
        Assert.False(controller.OnSpeechStarted(DateTimeOffset.UtcNow));

        controller.Resume();

        Assert.False(controller.IsBargedIn);
        Assert.Equal(1, execution.ResumeCalls);
        Assert.True(controller.OnSpeechStarted(DateTimeOffset.UtcNow));
    }

    private sealed class FakeExecutionControl : IExecutionControl
    {
        private CancellationTokenSource _emergency = new();

        public CancellationToken EmergencyToken => _emergency.Token;

        public bool IsPaused { get; private set; }

        public string? PauseReason { get; private set; }

        public string? EmergencyReason { get; private set; }

        public int ResumeCalls { get; private set; }

        public event EventHandler<ExecutionPausedEventArgs>? Paused;

        public event EventHandler? Resumed;

        public event EventHandler? EmergencyStopRequested;

        public void Pause(string reason)
        {
            IsPaused = true;
            PauseReason = reason;
            Paused?.Invoke(this, new ExecutionPausedEventArgs(reason, null));
        }

        public void Resume()
        {
            IsPaused = false;
            PauseReason = null;
            ResumeCalls++;
            Resumed?.Invoke(this, EventArgs.Empty);
        }

        public void EmergencyStop(string reason)
        {
            EmergencyReason = reason;
            _emergency.Cancel();
            EmergencyStopRequested?.Invoke(this, EventArgs.Empty);
        }

        public void Reset() => _emergency = new CancellationTokenSource();

        public Task WaitWhilePausedAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeSynthesizer : ISpeechSynthesizer
    {
        public bool IsAvailable => true;

        public bool IsSpeaking { get; private set; }

        public int StopCalls { get; private set; }

        public event EventHandler? Started;

        public event EventHandler? Finished;

        public Task SpeakAsync(string text, CancellationToken cancellationToken = default)
        {
            IsSpeaking = true;
            Started?.Invoke(this, EventArgs.Empty);
            IsSpeaking = false;
            Finished?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public void Stop()
        {
            StopCalls++;
            IsSpeaking = false;
        }

        public void Dispose()
        {
        }
    }
}
