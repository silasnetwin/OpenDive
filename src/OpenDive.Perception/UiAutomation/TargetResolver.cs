using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.UiAutomation;

/// <summary>
/// Re-resolves a previously used element against a fresh UIA tree. Coordinates
/// from an old observation are never reused blindly.
/// </summary>
public static class TargetResolver
{
    public const int DefaultMaximumDistancePx = 120;

    public static TargetResolution Resolve(
        TrackedTarget target,
        UiTreeSnapshot currentTree,
        int maximumDistancePx = DefaultMaximumDistancePx)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(currentTree);
        if (maximumDistancePx < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDistancePx));
        }

        var candidates = new List<Candidate>();
        foreach (var element in currentTree.Elements)
        {
            var score = 0;
            if (!string.IsNullOrEmpty(target.RuntimeId)
                && string.Equals(target.RuntimeId, element.RuntimeId, StringComparison.Ordinal))
            {
                score += 100;
            }

            if (!string.IsNullOrEmpty(target.AutomationId)
                && string.Equals(target.AutomationId, element.AutomationId, StringComparison.Ordinal))
            {
                score += 40;
            }

            if (!string.IsNullOrEmpty(target.Name)
                && string.Equals(target.Name, element.Name, StringComparison.Ordinal))
            {
                score += 20;
            }

            if (string.Equals(target.ControlType, element.ControlType, StringComparison.Ordinal))
            {
                score += 10;
            }

            var hasSpecificIdentity = !string.IsNullOrEmpty(target.RuntimeId)
                || !string.IsNullOrEmpty(target.AutomationId)
                || !string.IsNullOrEmpty(target.Name);
            var minimumScore = hasSpecificIdentity ? 20 : 10;
            if (score < minimumScore)
            {
                continue;
            }

            candidates.Add(new Candidate(element, score, CenterDistance(target.LastBounds, element.Bounds)));
        }

        if (candidates.Count == 0)
        {
            return new TargetResolution(
                TargetFreshness.Missing,
                null,
                null,
                "The target no longer exists in the current UI tree.");
        }

        var bestScore = candidates.Max(candidate => candidate.Score);
        var best = candidates
            .Where(candidate => candidate.Score == bestScore)
            .OrderBy(candidate => candidate.Distance)
            .ToArray();

        if (best.Length > 1 && Math.Abs(best[0].Distance - best[1].Distance) < 10)
        {
            return new TargetResolution(
                TargetFreshness.Ambiguous,
                null,
                null,
                "Multiple elements match the target equally well.");
        }

        var selected = best[0];
        var exactRuntimeId = !string.IsNullOrEmpty(target.RuntimeId)
            && string.Equals(target.RuntimeId, selected.Element.RuntimeId, StringComparison.Ordinal);
        if (!exactRuntimeId && selected.Distance > maximumDistancePx)
        {
            return new TargetResolution(
                TargetFreshness.Ambiguous,
                selected.Element,
                selected.Element.Bounds,
                $"The best match is {selected.Distance:F0}px away from the old position.");
        }

        var status = selected.Element.Bounds == target.LastBounds
            ? TargetFreshness.Fresh
            : TargetFreshness.Moved;
        return new TargetResolution(
            status,
            selected.Element,
            selected.Element.Bounds,
            status == TargetFreshness.Fresh
                ? "Target is still at the expected position."
                : "Target moved; use the new bounds.");
    }

    private static double CenterDistance(ScreenRect left, ScreenRect right)
    {
        var leftX = left.X + (left.Width / 2.0);
        var leftY = left.Y + (left.Height / 2.0);
        var rightX = right.X + (right.Width / 2.0);
        var rightY = right.Y + (right.Height / 2.0);
        var dx = leftX - rightX;
        var dy = leftY - rightY;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private sealed record Candidate(UiElementSnapshot Element, int Score, double Distance);
}
