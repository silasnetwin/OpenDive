using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Automation.Input;

public sealed record MousePathOptions(
    InputSpeedProfile Speed,
    bool Humanize,
    double CurveIntensity = 0.2,
    int Seed = 0);

public sealed record MousePath(IReadOnlyList<ScreenPoint> Points, TimeSpan Duration)
{
    public TimeSpan StepDelay => Points.Count == 0
        ? Duration
        : TimeSpan.FromMilliseconds(Math.Clamp(Duration.TotalMilliseconds / Points.Count, 2, 25));
}

/// <summary>
/// Generates a deterministic, eased pointer path. Humanized paths bend around the
/// straight line; the exact same seed always produces the exact same points.
/// </summary>
public static class MousePathGenerator
{
    public static MousePath Generate(ScreenPoint start, ScreenPoint end, MousePathOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.CurveIntensity < 0 || options.CurveIntensity > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "CurveIntensity must be between 0 and 1.");
        }

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance < 0.5)
        {
            return new MousePath([], DurationFor(distance, options.Speed));
        }

        var duration = DurationFor(distance, options.Speed);
        var steps = Math.Clamp((int)(duration.TotalMilliseconds / 12), 6, 90);
        var random = new Random(options.Seed == 0 ? Environment.TickCount : options.Seed);
        var bend = options.Humanize
            ? distance * options.CurveIntensity * ((random.NextDouble() * 2) - 1)
            : 0;
        var perpendicularX = distance == 0 ? 0 : -dy / distance;
        var perpendicularY = distance == 0 ? 0 : dx / distance;

        var control1 = new ScreenPoint(
            (int)Math.Round(start.X + (dx * 0.33) + (perpendicularX * bend)),
            (int)Math.Round(start.Y + (dy * 0.33) + (perpendicularY * bend)));
        var control2 = new ScreenPoint(
            (int)Math.Round(start.X + (dx * 0.66) + (perpendicularX * bend * 0.6)),
            (int)Math.Round(start.Y + (dy * 0.66) + (perpendicularY * bend * 0.6)));

        var points = new List<ScreenPoint>(steps);
        for (var index = 1; index <= steps; index++)
        {
            var linear = index / (double)steps;
            var t = Ease(linear);
            var point = CubicBezier(start, control1, control2, end, t);
            if (index == steps)
            {
                point = end;
            }

            if (points.Count == 0 || points[^1] != point)
            {
                points.Add(point);
            }
        }

        return new MousePath(points, duration);
    }

    private static TimeSpan DurationFor(double distance, InputSpeedProfile speed)
    {
        var milliseconds = speed switch
        {
            InputSpeedProfile.Cautious => Math.Min(900, 420 + (distance * 0.20)),
            InputSpeedProfile.Fast => Math.Min(220, 70 + (distance * 0.045)),
            _ => Math.Min(480, 190 + (distance * 0.10)),
        };
        return TimeSpan.FromMilliseconds(Math.Max(40, milliseconds));
    }

    private static double Ease(double t) => t * t * (3 - (2 * t));

    private static ScreenPoint CubicBezier(
        ScreenPoint start,
        ScreenPoint control1,
        ScreenPoint control2,
        ScreenPoint end,
        double t)
    {
        var inverse = 1 - t;
        var x = (inverse * inverse * inverse * start.X)
            + (3 * inverse * inverse * t * control1.X)
            + (3 * inverse * t * t * control2.X)
            + (t * t * t * end.X);
        var y = (inverse * inverse * inverse * start.Y)
            + (3 * inverse * inverse * t * control1.Y)
            + (3 * inverse * t * t * control2.Y)
            + (t * t * t * end.Y);
        return new ScreenPoint((int)Math.Round(x), (int)Math.Round(y));
    }
}
