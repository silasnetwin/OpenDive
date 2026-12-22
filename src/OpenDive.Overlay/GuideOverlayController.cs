using System.Windows;
using System.Windows.Threading;

namespace OpenDive.Overlay;

/// <summary>
/// Presents Guide steps at a readable pace. The action executor may finish its
/// observation-only steps instantly; the user still sees each hint for a minimum dwell
/// time. A future pill can call Advance instead of the timer.
/// </summary>
public sealed class GuideOverlayController : IDisposable
{
    private readonly OverlayService _overlay;
    private readonly Dispatcher _dispatcher;
    private readonly Queue<OverlayScene> _queue = new();
    private readonly DispatcherTimer _timer;
    private bool _completed;
    private bool _disposed;

    public GuideOverlayController(OverlayService overlay, TimeSpan? dwellTime = null)
    {
        _overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        _timer = new DispatcherTimer(
            dwellTime ?? TimeSpan.FromSeconds(3),
            DispatcherPriority.Background,
            OnTick,
            _dispatcher);
        _timer.Stop();
    }

    public int PendingCount => _queue.Count;

    public void Enqueue(OverlayScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(() => Enqueue(scene));
            return;
        }

        if (_disposed)
        {
            return;
        }

        _queue.Enqueue(scene);
        if (!_timer.IsEnabled)
        {
            ShowNext();
            _timer.Start();
        }
    }

    public void Complete()
    {
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(Complete);
            return;
        }

        _completed = true;
        if (_queue.Count == 0 && !_timer.IsEnabled)
        {
            _overlay.Hide();
        }
    }

    public void Cancel()
    {
        if (!_dispatcher.CheckAccess())
        {
            _ = _dispatcher.BeginInvoke(Cancel);
            return;
        }

        _queue.Clear();
        _timer.Stop();
        _completed = false;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_queue.Count > 0)
        {
            ShowNext();
            return;
        }

        _timer.Stop();
        if (_completed)
        {
            _completed = false;
            _overlay.Hide();
        }
    }

    private void ShowNext()
    {
        if (_queue.TryDequeue(out var scene))
        {
            _overlay.Show(scene);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
    }
}
