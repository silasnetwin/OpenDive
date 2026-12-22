using OpenDive.Core.Display;

namespace OpenDive.Overlay;

public enum OverlaySceneKind
{
    Hidden,
    Status,
    Preview,
    Guide,
    Action,
    Confirmation,
}

public enum OverlayAnnotationKind
{
    Dim,
    TargetFrame,
    StepBadge,
    Arrow,
    Label,
    InstructionCard,
    StatusCard,
    ClickRipple,
    CursorGhost,
}

public enum OverlayTone
{
    Accent,
    Info,
    Success,
    Warning,
    Danger,
    Muted,
}

/// <summary>
/// One drawable overlay element in physical screen coordinates. Cards carry their own
/// bounds; target frames use the target rectangle; arrows use start/end points.
/// </summary>
public sealed record OverlayAnnotation
{
    public required OverlayAnnotationKind Kind { get; init; }

    public ScreenRect? Bounds { get; init; }

    public ScreenPoint? Start { get; init; }

    public ScreenPoint? End { get; init; }

    public string? Text { get; init; }

    public string? SecondaryText { get; init; }

    public int? StepNumber { get; init; }

    public int? StepCount { get; init; }

    public OverlayTone Tone { get; init; } = OverlayTone.Accent;

    public bool IsActive { get; init; }

    public bool IsAnimated { get; init; }

    public double Opacity { get; init; } = 1;

    public double Progress { get; init; }
}

public sealed record OverlayScene(
    OverlaySceneKind Kind,
    string Title,
    string? Subtitle,
    IReadOnlyList<OverlayAnnotation> Annotations,
    DateTimeOffset CreatedAt)
{
    public static OverlayScene Hidden { get; } = new(
        OverlaySceneKind.Hidden,
        string.Empty,
        null,
        [],
        DateTimeOffset.UtcNow);

    public bool IsEmpty => Kind == OverlaySceneKind.Hidden || Annotations.Count == 0;
}
