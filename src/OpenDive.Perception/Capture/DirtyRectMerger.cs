using OpenDive.Core.Display;

namespace OpenDive.Perception.Capture;

/// <summary>
/// Coalesces dirty rectangles from DXGI into a small set of useful regions.
/// </summary>
public static class DirtyRectMerger
{
    public static IReadOnlyList<ScreenRect> Merge(IEnumerable<ScreenRect>? rectangles, int maxRectangles = 64)
    {
        if (maxRectangles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRectangles));
        }

        if (rectangles is null)
        {
            return [];
        }

        var working = rectangles
            .Where(rectangle => rectangle.Width > 0 && rectangle.Height > 0)
            .Distinct()
            .ToList();

        var merged = true;
        while (merged)
        {
            merged = false;
            for (var left = 0; left < working.Count && !merged; left++)
            {
                for (var right = left + 1; right < working.Count; right++)
                {
                    if (!Touches(working[left], working[right]))
                    {
                        continue;
                    }

                    working[left] = Union(working[left], working[right]);
                    working.RemoveAt(right);
                    merged = true;
                    break;
                }
            }
        }

        if (working.Count <= maxRectangles)
        {
            return working;
        }

        return [Union(working)];
    }

    private static bool Touches(ScreenRect left, ScreenRect right) =>
        left.X <= right.Right + 1
        && right.X <= left.Right + 1
        && left.Y <= right.Bottom + 1
        && right.Y <= left.Bottom + 1;

    private static ScreenRect Union(ScreenRect left, ScreenRect right)
    {
        var x = Math.Min(left.X, right.X);
        var y = Math.Min(left.Y, right.Y);
        return new ScreenRect(
            x,
            y,
            Math.Max(left.Right, right.Right) - x,
            Math.Max(left.Bottom, right.Bottom) - y);
    }

    private static ScreenRect Union(IReadOnlyList<ScreenRect> rectangles)
    {
        var result = rectangles[0];
        for (var index = 1; index < rectangles.Count; index++)
        {
            result = Union(result, rectangles[index]);
        }

        return result;
    }
}
