using OpenDive.Core.Automation;
using OpenDive.Core.Voice;

namespace OpenDive.Voice.Interaction;

public sealed record BargeInEventArgs(string Reason, TimeSpan Reaction);

/// <summary>
/// Reacts to the first speech window while the agent is active: stops TTS, pauses
/// execution at once and remembers that the resume belongs to this barge-in.
/// The reaction is synchronous with the VAD callback, so it stays well below 200 ms.
/// </summary>
public sealed class BargeInController
{
    private readonly IExecutionControl _execution;
    private readonly ISpeechSynthesizer? _synthesizer;
    private readonly Func<DateTimeOffset> _clock;
    private bool _bargedIn;

    public BargeInController(
        IExecutionControl execution,
        ISpeechSynthesizer? synthesizer = null,
        Func<DateTimeOffset>? clock = null)
    {
        _execution = execution ?? throw new ArgumentNullException(nameof(execution));
        _synthesizer = synthesizer;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public bool AgentIsActive { get; set; }

    public bool IsBargedIn => _bargedIn;

    public event EventHandler<BargeInEventArgs>? Triggered;

    public bool OnSpeechStarted(DateTimeOffset speechStartedAt)
    {
        if (!AgentIsActive || _bargedIn)
        {
            return false;
        }

        var reaction = _clock() - speechStartedAt;
        if (reaction < TimeSpan.Zero)
        {
            reaction = TimeSpan.Zero;
        }

        _synthesizer?.Stop();
        _execution.Pause("Spracheingabe (Barge-in)");
        _bargedIn = true;
        Triggered?.Invoke(this, new BargeInEventArgs("Spracheingabe", reaction));
        return true;
    }

    public void Resume()
    {
        if (!_bargedIn)
        {
            return;
        }

        _bargedIn = false;
        _execution.Resume();
    }

    /// <summary>Clears the barge-in mark without resuming (e.g. the run ended).</summary>
    public void Abandon()
    {
        _bargedIn = false;
    }
}
