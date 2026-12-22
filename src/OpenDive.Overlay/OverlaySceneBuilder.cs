using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Overlay;

/// <summary>
/// Turns action sequences into mode-specific overlay scenes. Preview and guide
/// scenes intentionally contain no interactive elements; the overlay stays click-through.
/// </summary>
public sealed class OverlaySceneBuilder
{
    private const double StatusCardWidthDip = 560;
    private const double StatusCardHeightDip = 74;
    private const double InstructionCardWidthDip = 620;
    private const double InstructionCardHeightDip = 96;
    private const double MarginDip = 28;
    private const double BadgeSizeDip = 28;

    public OverlayScene BuildDryRunPreview(
        ActionSequence sequence,
        int activeStepIndex,
        IReadOnlyList<MonitorLayout> monitors)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        sequence.Validate();
        var primary = PrimaryMonitor(monitors);
        var scale = primary.Dpi / 96.0;
        var active = ClampIndex(activeStepIndex, sequence.Steps.Count);
        var step = sequence.Steps[active];
        var annotations = new List<OverlayAnnotation>();

        AddDim(annotations, monitors, opacity: 0.12);
        annotations.Add(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.StatusCard,
            Bounds = CardRect(primary, StatusCardWidthDip, StatusCardHeightDip, top: true),
            Text = $"DRY RUN · Schritt {active + 1}/{sequence.Steps.Count}",
            SecondaryText = sequence.Goal,
            Tone = OverlayTone.Info,
            StepNumber = active + 1,
            StepCount = sequence.Steps.Count,
            Progress = (active + 1) / (double)sequence.Steps.Count,
        });
        AddTargetChain(annotations, sequence, active, scale);
        annotations.Add(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.InstructionCard,
            Bounds = CardRect(primary, InstructionCardWidthDip, InstructionCardHeightDip, top: false),
            Text = step.Description,
            SecondaryText = step.ExpectedOutcome ?? $"Geplant: {step.Action.Kind}",
            Tone = OverlayTone.Accent,
            StepNumber = active + 1,
            StepCount = sequence.Steps.Count,
            Progress = (active + 1) / (double)sequence.Steps.Count,
        });

        return new OverlayScene(
            OverlaySceneKind.Preview,
            "Dry Run",
            sequence.Goal,
            annotations,
            DateTimeOffset.UtcNow);
    }

    public OverlayScene BuildGuideStep(
        ActionSequence sequence,
        int stepIndex,
        IReadOnlyList<MonitorLayout> monitors,
        string? instructionOverride = null)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        sequence.Validate();
        var primary = PrimaryMonitor(monitors);
        var scale = primary.Dpi / 96.0;
        var index = ClampIndex(stepIndex, sequence.Steps.Count);
        var step = sequence.Steps[index];
        var targetBounds = step.Action.Target?.LastBounds;
        var cardBounds = CardRect(primary, InstructionCardWidthDip, InstructionCardHeightDip, top: true);
        var annotations = new List<OverlayAnnotation>();

        AddDim(annotations, monitors, opacity: 0.08);
        annotations.Add(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.InstructionCard,
            Bounds = cardBounds,
            Text = instructionOverride ?? step.Description,
            SecondaryText = step.ExpectedOutcome ?? "Folge dem markierten Ziel.",
            Tone = OverlayTone.Accent,
            StepNumber = index + 1,
            StepCount = sequence.Steps.Count,
            Progress = (index + 1) / (double)sequence.Steps.Count,
        });

        if (targetBounds is { } target)
        {
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.TargetFrame,
                Bounds = target,
                Tone = OverlayTone.Accent,
                IsActive = true,
                IsAnimated = true,
            });
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.StepBadge,
                Bounds = BadgeBounds(target, scale),
                StepNumber = index + 1,
                Tone = OverlayTone.Accent,
                IsActive = true,
            });
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.Arrow,
                Start = new ScreenPoint(cardBounds.X + (cardBounds.Width / 2), cardBounds.Bottom),
                End = new ScreenPoint(target.X + (target.Width / 2), target.Y),
                Tone = OverlayTone.Accent,
                IsActive = true,
                IsAnimated = true,
            });
        }

        annotations.Add(new OverlayAnnotation
        {
            Kind = OverlayAnnotationKind.Label,
            Bounds = LabelRect(primary, bottom: true),
            Text = "OpenDive führt nur visuell – du machst den Schritt.",
            SecondaryText = "Enter: weiter · Esc: abbrechen",
            Tone = OverlayTone.Muted,
        });

        return new OverlayScene(
            OverlaySceneKind.Guide,
            "Guide",
            sequence.Goal,
            annotations,
            DateTimeOffset.UtcNow);
    }

    public OverlayScene BuildActionStatus(
        ActionSequence sequence,
        int stepIndex,
        TargetResolution? target,
        string status,
        IReadOnlyList<MonitorLayout> monitors,
        bool showRipple = false)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        sequence.Validate();
        var primary = PrimaryMonitor(monitors);
        var scale = primary.Dpi / 96.0;
        var index = ClampIndex(stepIndex, sequence.Steps.Count);
        var step = sequence.Steps[index];
        var targetBounds = target?.Bounds ?? step.Action.Target?.LastBounds;
        var cardBounds = CardRect(primary, StatusCardWidthDip, StatusCardHeightDip, top: true);
        var annotations = new List<OverlayAnnotation>
        {
            new()
            {
                Kind = OverlayAnnotationKind.StatusCard,
                Bounds = cardBounds,
                Text = $"OpenDive · {step.Action.Kind}",
                SecondaryText = status,
                Tone = OverlayTone.Warning,
                StepNumber = index + 1,
                StepCount = sequence.Steps.Count,
                Progress = (index + 1) / (double)sequence.Steps.Count,
            },
        };

        if (targetBounds is { } targetRect)
        {
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.TargetFrame,
                Bounds = targetRect,
                Tone = OverlayTone.Warning,
                IsActive = true,
                IsAnimated = true,
            });
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.Arrow,
                Start = new ScreenPoint(cardBounds.X + (cardBounds.Width / 2), cardBounds.Bottom),
                End = new ScreenPoint(targetRect.X + (targetRect.Width / 2), targetRect.Y),
                Tone = OverlayTone.Warning,
                IsActive = true,
            });

            if (showRipple)
            {
                annotations.Add(new OverlayAnnotation
                {
                    Kind = OverlayAnnotationKind.ClickRipple,
                    Start = new ScreenPoint(
                        targetRect.X + (targetRect.Width / 2),
                        targetRect.Y + (targetRect.Height / 2)),
                    Tone = OverlayTone.Success,
                    IsAnimated = true,
                });
            }
        }

        return new OverlayScene(
            OverlaySceneKind.Action,
            "Action",
            sequence.Goal,
            annotations,
            DateTimeOffset.UtcNow);
    }

    public OverlayScene BuildConfirmation(
        ActionSequence sequence,
        int stepIndex,
        TargetResolution? target,
        string reason,
        IReadOnlyList<MonitorLayout> monitors)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        sequence.Validate();
        var primary = PrimaryMonitor(monitors);
        var index = ClampIndex(stepIndex, sequence.Steps.Count);
        var step = sequence.Steps[index];
        var targetBounds = target?.Bounds ?? step.Action.Target?.LastBounds;
        var annotations = new List<OverlayAnnotation>
        {
            new()
            {
                Kind = OverlayAnnotationKind.StatusCard,
                Bounds = CardRect(primary, StatusCardWidthDip, StatusCardHeightDip, top: true),
                Text = "Bestätigung erforderlich",
                SecondaryText = reason,
                Tone = OverlayTone.Danger,
                StepNumber = index + 1,
                StepCount = sequence.Steps.Count,
            },
        };

        if (targetBounds is { } bounds)
        {
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.TargetFrame,
                Bounds = bounds,
                Tone = OverlayTone.Danger,
                IsActive = true,
                IsAnimated = true,
            });
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.Label,
                Bounds = LabelAbove(bounds, primary.Dpi / 96.0),
                Text = step.Description,
                SecondaryText = "Bestätigung in der Pill erforderlich",
                Tone = OverlayTone.Danger,
            });
        }

        return new OverlayScene(
            OverlaySceneKind.Confirmation,
            "Confirmation",
            sequence.Goal,
            annotations,
            DateTimeOffset.UtcNow);
    }

    private static void AddTargetChain(
        List<OverlayAnnotation> annotations,
        ActionSequence sequence,
        int activeIndex,
        double scale)
    {
        ScreenPoint? previousCenter = null;
        for (var index = 0; index < sequence.Steps.Count; index++)
        {
            var step = sequence.Steps[index];
            if (step.Action.Target is not { } tracked)
            {
                continue;
            }

            var bounds = tracked.LastBounds;
            var isActive = index == activeIndex;
            var tone = isActive ? OverlayTone.Accent : OverlayTone.Muted;
            var center = new ScreenPoint(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));

            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.TargetFrame,
                Bounds = bounds,
                Tone = tone,
                IsActive = isActive,
                IsAnimated = isActive,
                Opacity = isActive ? 1 : 0.65,
            });
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.StepBadge,
                Bounds = BadgeBounds(bounds, scale),
                StepNumber = index + 1,
                Tone = tone,
                IsActive = isActive,
            });

            if (previousCenter is { } previous)
            {
                annotations.Add(new OverlayAnnotation
                {
                    Kind = OverlayAnnotationKind.Arrow,
                    Start = previous,
                    End = center,
                    Tone = tone,
                    IsActive = isActive,
                    Opacity = isActive ? 1 : 0.55,
                });
            }

            previousCenter = center;
        }
    }

    private static void AddDim(
        List<OverlayAnnotation> annotations,
        IReadOnlyList<MonitorLayout> monitors,
        double opacity)
    {
        foreach (var monitor in monitors)
        {
            annotations.Add(new OverlayAnnotation
            {
                Kind = OverlayAnnotationKind.Dim,
                Bounds = monitor.Bounds,
                Tone = OverlayTone.Muted,
                Opacity = opacity,
            });
        }
    }

    private static MonitorLayout PrimaryMonitor(IReadOnlyList<MonitorLayout> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        return monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors[0];
    }

    private static int ClampIndex(int index, int count) => Math.Clamp(index, 0, count - 1);

    private static ScreenPoint Center(ScreenRect rect) =>
        new(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2));

    private static ScreenRect BadgeBounds(ScreenRect target, double scale)
    {
        var size = (int)Math.Round(BadgeSizeDip * scale);
        return new ScreenRect(target.X - (size / 3), target.Y - (size / 3), size, size);
    }

    private static ScreenRect CardRect(
        MonitorLayout monitor,
        double widthDip,
        double heightDip,
        bool top)
    {
        var scale = monitor.Dpi / 96.0;
        var width = (int)Math.Round(widthDip * scale);
        var height = (int)Math.Round(heightDip * scale);
        var margin = (int)Math.Round(MarginDip * scale);
        var x = monitor.WorkArea.X + ((monitor.WorkArea.Width - width) / 2);
        var y = top
            ? monitor.WorkArea.Y + margin
            : monitor.WorkArea.Bottom - height - margin;
        return new ScreenRect(x, y, width, height).ClampInside(monitor.WorkArea);
    }

    private static ScreenRect LabelRect(MonitorLayout monitor, bool bottom)
    {
        var scale = monitor.Dpi / 96.0;
        var width = (int)Math.Round(360 * scale);
        var height = (int)Math.Round(52 * scale);
        var margin = (int)Math.Round(24 * scale);
        var x = monitor.WorkArea.X + ((monitor.WorkArea.Width - width) / 2);
        var y = bottom
            ? monitor.WorkArea.Bottom - height - margin
            : monitor.WorkArea.Y + margin;
        return new ScreenRect(x, y, width, height).ClampInside(monitor.WorkArea);
    }

    private static ScreenRect LabelAbove(ScreenRect target, double scale)
    {
        var width = (int)Math.Round(360 * scale);
        var height = (int)Math.Round(52 * scale);
        return new ScreenRect(
            target.X + ((target.Width - width) / 2),
            Math.Max(0, target.Y - height - 8),
            width,
            height);
    }
}
