using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Core.Automation;

/// <summary>
/// A UIA element remembered across steps. Coordinates are intentionally paired with
/// identity data so old bounds are never reused without re-validation.
/// </summary>
public sealed record TrackedTarget(
    string? RuntimeId,
    string? AutomationId,
    string? Name,
    string ControlType,
    ScreenRect LastBounds)
{
    public static TrackedTarget FromElement(UiElementSnapshot element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return new TrackedTarget(
            element.RuntimeId,
            element.AutomationId,
            element.Name,
            element.ControlType,
            element.Bounds);
    }
}

public enum TargetFreshness
{
    Fresh,
    Moved,
    Missing,
    Ambiguous,
    InvalidWindow,
}

public sealed record TargetResolution(
    TargetFreshness Status,
    UiElementSnapshot? Element,
    ScreenRect? Bounds,
    string Message)
{
    public bool IsUsable => Status is TargetFreshness.Fresh or TargetFreshness.Moved;
}

public interface ITargetValidator
{
    Task<TargetResolution> ValidateAsync(
        TrackedTarget target,
        long? expectedWindowHandle,
        CancellationToken cancellationToken = default);
}
