using OpenDive.Core.Perception;

namespace OpenDive.Perception.Capture;

/// <summary>
/// Keeps only the newest frame per monitor. Slow consumers therefore skip frames
/// instead of growing an unbounded queue.
/// </summary>
public sealed class FrameBroker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, CapturedFrame> _latest = new(StringComparer.OrdinalIgnoreCase);
    private long _publishedCount;

    public long PublishedCount => Interlocked.Read(ref _publishedCount);

    public void Publish(CapturedFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        lock (_gate)
        {
            _latest[frame.Monitor.DeviceName] = frame;
        }

        Interlocked.Increment(ref _publishedCount);
    }

    public CapturedFrame? GetLatest(string monitorDeviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(monitorDeviceName);
        lock (_gate)
        {
            return _latest.GetValueOrDefault(monitorDeviceName);
        }
    }

    public IReadOnlyList<CapturedFrame> GetAll()
    {
        lock (_gate)
        {
            return _latest.Values.ToArray();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _latest.Clear();
        }
    }
}
