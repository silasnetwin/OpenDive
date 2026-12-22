using OpenDive.Core.Automation;

namespace OpenDive.Automation.Actions;

public sealed class NullActionObserver : IActionObserver
{
    public void OnSequenceStarted(ActionSequence sequence)
    {
    }

    public void OnStepStarting(ActionStep step, int index)
    {
    }

    public void OnStepCompleted(ActionStepResult result, int index)
    {
    }

    public void OnSequenceCompleted(ActionSequenceResult result)
    {
    }
}
