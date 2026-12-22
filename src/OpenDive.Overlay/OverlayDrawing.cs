using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OpenDive.Overlay;

/// <summary>
/// Shared drawing code for the live overlay canvas and the headless snapshot renderer.
/// All coordinates are DIPs local to one monitor.
/// </summary>
internal static class OverlayDrawing
{
    private static readonly Brush CardBackground = Frozen(new SolidColorBrush(Color.FromArgb(240, 20, 20, 24)));
    private static readonly Brush CardBackgroundSoft = Frozen(new SolidColorBrush(Color.FromArgb(222, 20, 20, 24)));
    private static readonly Brush TextPrimary = Frozen(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly Brush TextSecondary = Frozen(new SolidColorBrush(Color.FromRgb(161, 167, 184)));
    private static readonly Brush DimBrush = Frozen(new SolidColorBrush(Colors.Black));
    private static readonly Brush TrackBrush = Frozen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)));
    private static readonly Brush ShadowBrush = Frozen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)));
    private static readonly Dictionary<OverlayTone, Brush> ToneBrushes = new()
    {
        [OverlayTone.Accent] = Frozen(new SolidColorBrush(Color.FromRgb(34, 211, 238))),
        [OverlayTone.Info] = Frozen(new SolidColorBrush(Color.FromRgb(165, 180, 252))),
        [OverlayTone.Success] = Frozen(new SolidColorBrush(Color.FromRgb(52, 211, 153))),
        [OverlayTone.Warning] = Frozen(new SolidColorBrush(Color.FromRgb(255, 185, 87))),
        [OverlayTone.Danger] = Frozen(new SolidColorBrush(Color.FromRgb(255, 107, 107))),
        [OverlayTone.Muted] = Frozen(new SolidColorBrush(Color.FromRgb(161, 167, 184))),
    };

    public static void Draw(
        DrawingContext drawingContext,
        MonitorOverlayFrame frame,
        double animationSeconds,
        double pixelsPerDip)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        ArgumentNullException.ThrowIfNull(frame);

        foreach (var annotation in frame.Annotations)
        {
            drawingContext.PushOpacity(Math.Clamp(annotation.Opacity, 0, 1));
            try
            {
                DrawAnnotation(drawingContext, annotation, animationSeconds, pixelsPerDip);
            }
            finally
            {
                drawingContext.Pop();
            }
        }
    }

    private static void DrawAnnotation(
        DrawingContext dc,
        ProjectedOverlayAnnotation annotation,
        double animationSeconds,
        double pixelsPerDip)
    {
        var tone = ToneBrushes[annotation.Tone];
        var pulse = 0.5 + (0.5 * Math.Sin(animationSeconds * Math.PI * 2 * 0.75));
        switch (annotation.Kind)
        {
            case OverlayAnnotationKind.Dim:
                if (annotation.Bounds is { } dimBounds)
                {
                    dc.DrawRectangle(DimBrush, null, ToRect(dimBounds));
                }

                break;
            case OverlayAnnotationKind.TargetFrame:
                if (annotation.Bounds is { } targetBounds)
                {
                    DrawTargetFrame(dc, ToRect(targetBounds), tone, annotation.IsActive, pulse);
                }

                break;
            case OverlayAnnotationKind.StepBadge:
                if (annotation.Bounds is { } badgeBounds && annotation.StepNumber is { } badgeNumber)
                {
                    DrawStepBadge(dc, ToRect(badgeBounds), badgeNumber, tone, pixelsPerDip);
                }

                break;
            case OverlayAnnotationKind.Arrow:
                if (annotation.Start is { } start && annotation.End is { } end)
                {
                    DrawArrow(dc, start, end, tone, annotation.IsActive, animationSeconds);
                }

                break;
            case OverlayAnnotationKind.Label:
                if (annotation.Bounds is { } labelBounds)
                {
                    DrawLabel(dc, ToRect(labelBounds), annotation, tone, pixelsPerDip);
                }

                break;
            case OverlayAnnotationKind.InstructionCard:
                if (annotation.Bounds is { } instructionBounds)
                {
                    DrawInstructionCard(dc, ToRect(instructionBounds), annotation, tone, pixelsPerDip);
                }

                break;
            case OverlayAnnotationKind.StatusCard:
                if (annotation.Bounds is { } statusBounds)
                {
                    DrawStatusCard(dc, ToRect(statusBounds), annotation, tone, pixelsPerDip);
                }

                break;
            case OverlayAnnotationKind.ClickRipple:
                if (annotation.Start is { } ripplePoint)
                {
                    DrawRipple(dc, ripplePoint, tone, animationSeconds);
                }

                break;
            case OverlayAnnotationKind.CursorGhost:
                if (annotation.Start is { } cursorPoint)
                {
                    DrawCursorGhost(dc, cursorPoint, tone);
                }

                break;
        }
    }

    private static void DrawTargetFrame(DrawingContext dc, Rect rect, Brush tone, bool active, double pulse)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        var radius = Math.Min(12, Math.Min(rect.Width, rect.Height) / 4);
        var fill = new SolidColorBrush(((SolidColorBrush)tone).Color) { Opacity = active ? 0.06 : 0.025 };
        fill.Freeze();
        dc.DrawRoundedRectangle(fill, null, rect, radius, radius);

        var thickness = active ? 2.0 + (pulse * 1.2) : 1.4;
        var pen = new Pen(tone, thickness);
        dc.DrawRoundedRectangle(null, pen, rect, radius, radius);

        var corner = Math.Min(20, Math.Min(rect.Width, rect.Height) / 3);
        var cornerPen = new Pen(tone, active ? 3.0 : 2.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var left = rect.Left;
        var top = rect.Top;
        var right = rect.Right;
        var bottom = rect.Bottom;
        dc.DrawLine(cornerPen, new Point(left, top + corner), new Point(left, top));
        dc.DrawLine(cornerPen, new Point(left, top), new Point(left + corner, top));
        dc.DrawLine(cornerPen, new Point(right - corner, top), new Point(right, top));
        dc.DrawLine(cornerPen, new Point(right, top), new Point(right, top + corner));
        dc.DrawLine(cornerPen, new Point(right, bottom - corner), new Point(right, bottom));
        dc.DrawLine(cornerPen, new Point(right, bottom), new Point(right - corner, bottom));
        dc.DrawLine(cornerPen, new Point(left + corner, bottom), new Point(left, bottom));
        dc.DrawLine(cornerPen, new Point(left, bottom), new Point(left, bottom - corner));
    }

    private static void DrawStepBadge(
        DrawingContext dc,
        Rect rect,
        int stepNumber,
        Brush tone,
        double pixelsPerDip)
    {
        var radius = Math.Min(rect.Width, rect.Height) / 2;
        var center = new Point(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2));
        dc.DrawEllipse(ShadowBrush, null, new Point(center.X + 1.5, center.Y + 2), radius + 1, radius + 1);
        dc.DrawEllipse(tone, new Pen(Frozen(new SolidColorBrush(Color.FromArgb(180, 255, 255, 255))), 1), center, radius, radius);
        var text = CreateText(stepNumber.ToString(CultureInfo.InvariantCulture), 12, Brushes.White, radius * 2, FontWeights.Bold, pixelsPerDip);
        dc.DrawText(text, new Point(center.X - (text.Width / 2), center.Y - (text.Height / 2)));
    }

    private static void DrawArrow(
        DrawingContext dc,
        OverlayPoint start,
        OverlayPoint end,
        Brush tone,
        bool active,
        double animationSeconds)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 2)
        {
            return;
        }

        var nx = -dy / length;
        var ny = dx / length;
        var wobble = Math.Sin(animationSeconds * Math.PI * 1.5) * (active ? 6 : 0);
        var bend = Math.Min(56, length * 0.18) + wobble;
        var control1 = new Point(start.X + (dx * 0.33) + (nx * bend), start.Y + (dy * 0.33) + (ny * bend));
        var control2 = new Point(start.X + (dx * 0.66) + (nx * bend), start.Y + (dy * 0.66) + (ny * bend));
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(start.X, start.Y), isFilled: false, isClosed: false);
            context.BezierTo(control1, control2, new Point(end.X, end.Y), isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        var pen = new Pen(tone, active ? 2.4 : 1.6)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashStyle = active ? DashStyles.Solid : new DashStyle([4, 4], 0),
        };
        dc.DrawGeometry(null, pen, geometry);

        var angle = Math.Atan2(end.Y - control2.Y, end.X - control2.X);
        var headSize = active ? 12.0 : 9.0;
        var head = new StreamGeometry();
        using (var context = head.Open())
        {
            context.BeginFigure(new Point(end.X, end.Y), isFilled: true, isClosed: true);
            context.LineTo(
                new Point(
                    end.X - (headSize * Math.Cos(angle - (Math.PI / 6))),
                    end.Y - (headSize * Math.Sin(angle - (Math.PI / 6)))),
                isStroked: true,
                isSmoothJoin: false);
            context.LineTo(
                new Point(
                    end.X - (headSize * Math.Cos(angle + (Math.PI / 6))),
                    end.Y - (headSize * Math.Sin(angle + (Math.PI / 6)))),
                isStroked: true,
                isSmoothJoin: false);
        }

        head.Freeze();
        dc.DrawGeometry(tone, null, head);
    }

    private static void DrawLabel(
        DrawingContext dc,
        Rect rect,
        ProjectedOverlayAnnotation annotation,
        Brush tone,
        double pixelsPerDip)
    {
        DrawCard(dc, rect, tone, 10);
        DrawText(dc, annotation.Text, new Point(rect.X + 12, rect.Y + 8), 11, TextPrimary, rect.Width - 24, FontWeights.SemiBold, pixelsPerDip);
        if (!string.IsNullOrWhiteSpace(annotation.SecondaryText))
        {
            DrawText(dc, annotation.SecondaryText, new Point(rect.X + 12, rect.Y + 25), 10, TextSecondary, rect.Width - 24, FontWeights.Normal, pixelsPerDip);
        }
    }

    private static void DrawInstructionCard(
        DrawingContext dc,
        Rect rect,
        ProjectedOverlayAnnotation annotation,
        Brush tone,
        double pixelsPerDip)
    {
        DrawCard(dc, rect, tone, 14);
        var accent = new Rect(rect.X, rect.Y + 14, 3, Math.Max(1, rect.Height - 28));
        dc.DrawRoundedRectangle(tone, null, accent, 2, 2);
        var left = rect.X + 18;
        var width = rect.Width - 36;
        var textTop = rect.Y + 14;

        if (annotation.StepNumber is { } number && annotation.StepCount is { } count)
        {
            var counter = CreateText($"SCHRITT {number}/{count}", 9.5, tone, 150, FontWeights.Bold, pixelsPerDip);
            dc.DrawText(counter, new Point(rect.Right - counter.Width - 18, rect.Y + 12));
        }

        DrawText(dc, annotation.Text, new Point(left, textTop), 14, TextPrimary, width, FontWeights.SemiBold, pixelsPerDip);
        if (!string.IsNullOrWhiteSpace(annotation.SecondaryText))
        {
            DrawText(dc, annotation.SecondaryText, new Point(left, textTop + 27), 10.5, TextSecondary, width, FontWeights.Normal, pixelsPerDip);
        }

        if (annotation.StepCount is > 0)
        {
            DrawProgress(dc, new Rect(left, rect.Bottom - 13, width, 4), annotation.Progress, tone);
        }
    }

    private static void DrawStatusCard(
        DrawingContext dc,
        Rect rect,
        ProjectedOverlayAnnotation annotation,
        Brush tone,
        double pixelsPerDip)
    {
        DrawCard(dc, rect, tone, 12);
        DrawText(dc, annotation.Text, new Point(rect.X + 16, rect.Y + 10), 13, TextPrimary, rect.Width - 32, FontWeights.SemiBold, pixelsPerDip);
        if (!string.IsNullOrWhiteSpace(annotation.SecondaryText))
        {
            DrawText(dc, annotation.SecondaryText, new Point(rect.X + 16, rect.Y + 30), 10.5, TextSecondary, rect.Width - (annotation.StepCount is > 0 ? 100 : 32), FontWeights.Normal, pixelsPerDip);
        }

        if (annotation.StepNumber is { } number && annotation.StepCount is { } count)
        {
            var counter = CreateText($"{number}/{count}", 10, tone, 80, FontWeights.Bold, pixelsPerDip);
            dc.DrawText(counter, new Point(rect.Right - counter.Width - 16, rect.Y + 11));
            DrawProgress(dc, new Rect(rect.X + 16, rect.Bottom - 13, rect.Width - 32, 4), annotation.Progress, tone);
        }
    }

    private static void DrawProgress(DrawingContext dc, Rect rect, double progress, Brush tone)
    {
        dc.DrawRoundedRectangle(TrackBrush, null, rect, 2, 2);
        var clamped = Math.Clamp(progress, 0, 1);
        if (clamped > 0)
        {
            dc.DrawRoundedRectangle(tone, null, new Rect(rect.X, rect.Y, rect.Width * clamped, rect.Height), 2, 2);
        }
    }

    private static void DrawRipple(DrawingContext dc, OverlayPoint point, Brush tone, double animationSeconds)
    {
        var phase = animationSeconds % 1.0;
        var radius = 8 + (36 * phase);
        var opacity = 1 - phase;
        dc.PushOpacity(opacity);
        dc.DrawEllipse(null, new Pen(tone, 2.5), new Point(point.X, point.Y), radius, radius);
        dc.DrawEllipse(null, new Pen(tone, 1.2), new Point(point.X, point.Y), radius * 0.55, radius * 0.55);
        dc.Pop();
    }

    private static void DrawCursorGhost(DrawingContext dc, OverlayPoint point, Brush tone)
    {
        dc.DrawEllipse(null, new Pen(tone, 1.5), new Point(point.X, point.Y), 9, 9);
        dc.DrawEllipse(tone, null, new Point(point.X, point.Y), 2.5, 2.5);
    }

    private static void DrawCard(DrawingContext dc, Rect rect, Brush border, double radius)
    {
        var shadow = new Rect(rect.X + 2, rect.Y + 4, rect.Width, rect.Height);
        dc.DrawRoundedRectangle(ShadowBrush, null, shadow, radius, radius);
        dc.DrawRoundedRectangle(CardBackground, new Pen(border, 1.2), rect, radius, radius);
    }

    private static void DrawText(
        DrawingContext dc,
        string? text,
        Point origin,
        double size,
        Brush brush,
        double maxWidth,
        FontWeight weight,
        double pixelsPerDip)
    {
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 1)
        {
            return;
        }

        var formatted = CreateText(text, size, brush, maxWidth, weight, pixelsPerDip);
        dc.DrawText(formatted, origin);
    }

    private static FormattedText CreateText(
        string text,
        double size,
        Brush brush,
        double maxWidth,
        FontWeight weight,
        double pixelsPerDip) =>
        new(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(
                new FontFamily("Segoe UI Variable Text"),
                FontStyles.Normal,
                weight,
                FontStretches.Normal),
            size,
            brush,
            pixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, maxWidth),
            MaxTextHeight = size * 2.7,
            Trimming = TextTrimming.CharacterEllipsis,
        };

    private static Rect ToRect(OverlayRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
