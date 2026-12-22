using System.Windows;
using System.Windows.Media;

namespace OpenDive.Overlay;

internal sealed class OverlayCanvas : FrameworkElement
{
    private MonitorOverlayFrame? _frame;
    private double _animationSeconds;

    public void UpdateFrame(MonitorOverlayFrame frame)
    {
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
        InvalidateVisual();
    }

    public void SetAnimationTime(double seconds)
    {
        _animationSeconds = seconds;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_frame is null)
        {
            return;
        }

        OverlayDrawing.Draw(
            drawingContext,
            _frame,
            _animationSeconds,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}
