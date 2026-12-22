namespace OpenDive.Core.Automation;

/// <summary>
/// Fans observer events out to several consumers (UI log, overlay, diagnostics)
/// without letting one failing observer stop the others.
/// </summary>
public sealed class CompositeActionObserver : IActionObserver
{
    private readonly IReadOnlyList<IActionObserver> _observers;
    private readonly Action<Exception>? _onError;

    public CompositeActionObserver(
        IEnumerable<IActionObserver> observers,
        Action<Exception>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(observers);
        _observers = observers.ToArray();
        _onError = onError;
    }

    public void OnSequenceStarted(ActionSequence sequence) =>
        ForEach(observer => observer.OnSequenceStarted(sequence));

    public void OnStepStarting(ActionStep step, int index) =>
        ForEach(observer => observer.OnStepStarting(step, index));

    public void OnStepCompleted(ActionStepResult result, int index) =>
        ForEach(observer => observer.OnStepCompleted(result, index));

    public void OnSequenceCompleted(ActionSequenceResult result) =>
        ForEach(observer => observer.OnSequenceCompleted(result));

    private void ForEach(Action<IActionObserver> action)
    {
        foreach (var observer in _observers)
        {
            try
            {
                action(observer);
            }
            catch (Exception exception)
            {
                _onError?.Invoke(exception);
            }
        }
    }
}
