namespace OpenDive.Perception.Capture;

/// <summary>
/// Backs observation capture off while nothing relevant changes and snaps back to
/// the minimum interval on activity. The actual capture loop is wired in later phases.
/// </summary>
public sealed class AdaptiveCaptureRateController
{
    private readonly TimeSpan _minimumInterval;
    private readonly TimeSpan _maximumInterval;
    private readonly TimeSpan _backoffStep;
    private TimeSpan _currentInterval;

    public AdaptiveCaptureRateController(
        TimeSpan? minimumInterval = null,
        TimeSpan? maximumInterval = null,
        TimeSpan? backoffStep = null)
    {
        _minimumInterval = minimumInterval ?? TimeSpan.FromMilliseconds(33);
        _maximumInterval = maximumInterval ?? TimeSpan.FromMilliseconds(500);
        _backoffStep = backoffStep ?? TimeSpan.FromMilliseconds(50);

        if (_minimumInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumInterval));
        }

        if (_maximumInterval < _minimumInterval)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumInterval));
        }

        if (_backoffStep <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(backoffStep));
        }

        _currentInterval = _minimumInterval;
    }

    public TimeSpan CurrentInterval => _currentInterval;

    public TimeSpan Observe(bool hasRelevantChange, bool agentIsActing)
    {
        if (agentIsActing || hasRelevantChange)
        {
            _currentInterval = _minimumInterval;
        }
        else
        {
            var next = Math.Min(
                _maximumInterval.TotalMilliseconds,
                _currentInterval.TotalMilliseconds + _backoffStep.TotalMilliseconds);
            _currentInterval = TimeSpan.FromMilliseconds(next);
        }

        return _currentInterval;
    }

    public void Reset() => _currentInterval = _minimumInterval;
}
