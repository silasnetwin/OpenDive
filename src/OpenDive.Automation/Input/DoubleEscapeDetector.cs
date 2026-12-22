using System.Diagnostics;

namespace OpenDive.Automation.Input;

/// <summary>
/// Pure timing logic for the double-Escape kill switch.
/// </summary>
public sealed class DoubleEscapeDetector
{
    private readonly long _windowTicks;
    private long? _lastEscape;

    public DoubleEscapeDetector(TimeSpan? window = null)
    {
        var effective = window ?? TimeSpan.FromMilliseconds(600);
        if (effective <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        _windowTicks = (long)(effective.TotalSeconds * Stopwatch.Frequency);
    }

    public TimeSpan Window => TimeSpan.FromSeconds((double)_windowTicks / Stopwatch.Frequency);

    /// <summary>Returns true exactly once for two presses inside the window.</summary>
    public bool Register(long timestamp)
    {
        if (_lastEscape is { } previous && timestamp - previous <= _windowTicks)
        {
            _lastEscape = null;
            return true;
        }

        _lastEscape = timestamp;
        return false;
    }

    public void Reset() => _lastEscape = null;
}
