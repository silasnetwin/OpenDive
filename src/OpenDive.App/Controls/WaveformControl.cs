using System.Windows;
using System.Windows.Media;

namespace OpenDive.App.Controls;

/// <summary>
/// Draws the pill's 18-bar live waveform. Bars are vector rounded rectangles with
/// alternating cyan/indigo accents; inactive bars show a calm idle pattern.
/// </summary>
public sealed class WaveformControl : FrameworkElement
{
    public static readonly DependencyProperty LevelsProperty = DependencyProperty.Register(
        nameof(Levels),
        typeof(IReadOnlyList<float>),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarCountProperty = DependencyProperty.Register(
        nameof(BarCount),
        typeof(int),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(18, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarWidthProperty = DependencyProperty.Register(
        nameof(BarWidth),
        typeof(double),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(2.5, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarGapProperty = DependencyProperty.Register(
        nameof(BarGap),
        typeof(double),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinimumBarHeightProperty = DependencyProperty.Register(
        nameof(MinimumBarHeight),
        typeof(double),
        typeof(WaveformControl),
        new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Primary = Frozen("#8AEBFF");
    private static readonly Brush Secondary = Frozen("#A5B4FC");
    private static readonly Brush Accent = Frozen("#22D3EE");

    public IReadOnlyList<float>? Levels
    {
        get => (IReadOnlyList<float>?)GetValue(LevelsProperty);
        set => SetValue(LevelsProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public int BarCount
    {
        get => (int)GetValue(BarCountProperty);
        set => SetValue(BarCountProperty, value);
    }

    public double BarWidth
    {
        get => (double)GetValue(BarWidthProperty);
        set => SetValue(BarWidthProperty, value);
    }

    public double BarGap
    {
        get => (double)GetValue(BarGapProperty);
        set => SetValue(BarGapProperty, value);
    }

    public double MinimumBarHeight
    {
        get => (double)GetValue(MinimumBarHeightProperty);
        set => SetValue(MinimumBarHeightProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = (BarCount * BarWidth) + (Math.Max(0, BarCount - 1) * BarGap);
        var height = double.IsInfinity(availableSize.Height) ? 24 : availableSize.Height;
        return new Size(width, Math.Min(height, 32));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var count = Math.Max(1, BarCount);
        var width = Math.Max(1, BarWidth);
        var gap = Math.Max(0, BarGap);
        var totalWidth = (count * width) + ((count - 1) * gap);
        var left = Math.Max(0, (ActualWidth - totalWidth) / 2);
        var height = Math.Max(1, ActualHeight);
        var levels = Levels;

        for (var index = 0; index < count; index++)
        {
            var level = levels is not null && index < levels.Count
                ? Math.Clamp(levels[index], 0f, 1f)
                : 0f;
            if (!IsActive)
            {
                level = 0.12f + (0.08f * MathF.Abs(MathF.Sin(index * 0.9f)));
            }

            var barHeight = Math.Max(MinimumBarHeight, level * height);
            var x = left + (index * (width + gap));
            var y = (height - barHeight) / 2;
            drawingContext.DrawRoundedRectangle(
                BrushFor(index),
                null,
                new Rect(x, y, width, barHeight),
                width / 2,
                width / 2);
        }
    }

    private static Brush BrushFor(int index) => (index % 6) switch
    {
        2 or 5 => Secondary,
        3 => Accent,
        _ => Primary,
    };

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
