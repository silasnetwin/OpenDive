namespace OpenDive.Core.Display;

public readonly record struct ScreenPoint(int X, int Y);

public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public long Area => Width <= 0 || Height <= 0 ? 0 : (long)Width * Height;

    public bool Contains(ScreenPoint point) =>
        point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    public bool Intersects(ScreenRect other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;

    public ScreenRect Intersect(ScreenRect other)
    {
        var left = Math.Max(X, other.X);
        var top = Math.Max(Y, other.Y);
        var right = Math.Min(Right, other.Right);
        var bottom = Math.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top
            ? new ScreenRect(left, top, 0, 0)
            : new ScreenRect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Moves the rectangle inside the container. If it is larger than the container,
    /// it is aligned to the container's top-left corner.
    /// </summary>
    public ScreenRect ClampInside(ScreenRect container)
    {
        var x = Math.Max(container.X, Math.Min(X, container.Right - Width));
        var y = Math.Max(container.Y, Math.Min(Y, container.Bottom - Height));
        return this with { X = x, Y = y };
    }
}

public sealed record MonitorLayout(
    string DeviceName,
    ScreenRect Bounds,
    ScreenRect WorkArea,
    uint Dpi,
    bool IsPrimary);

public readonly record struct PillPlacement(string MonitorDeviceName, ScreenRect Bounds);

public static class PillPlacementCalculator
{
    public const int MarginPx = 24;

    public static PillPlacement Calculate(
        IReadOnlyList<MonitorLayout> monitors,
        ScreenPoint cursorPosition,
        int pillWidth,
        int pillHeight,
        ScreenPoint? savedPosition = null)
    {
        ArgumentNullException.ThrowIfNull(monitors);

        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        if (pillWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pillWidth));
        }

        if (pillHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pillHeight));
        }

        var monitor = SelectMonitor(monitors, cursorPosition, savedPosition, pillWidth, pillHeight);

        if (savedPosition is { } saved)
        {
            var savedRect = new ScreenRect(saved.X, saved.Y, pillWidth, pillHeight);
            if (monitors.Any(candidate => candidate.WorkArea.Intersects(savedRect) || savedRect.Intersects(candidate.Bounds)))
            {
                return new PillPlacement(monitor.DeviceName, savedRect.ClampInside(monitor.WorkArea));
            }
        }

        var workArea = monitor.WorkArea;
        var centeredX = workArea.X + ((workArea.Width - pillWidth) / 2);
        var bottomY = workArea.Bottom - pillHeight - MarginPx;
        var rect = new ScreenRect(centeredX, bottomY, pillWidth, pillHeight).ClampInside(workArea);
        return new PillPlacement(monitor.DeviceName, rect);
    }

    private static MonitorLayout SelectMonitor(
        IReadOnlyList<MonitorLayout> monitors,
        ScreenPoint cursorPosition,
        ScreenPoint? savedPosition,
        int pillWidth,
        int pillHeight)
    {
        if (savedPosition is { } saved)
        {
            var savedRect = new ScreenRect(saved.X, saved.Y, pillWidth, pillHeight);
            var best = monitors
                .Select(monitor => (Monitor: monitor, Area: monitor.WorkArea.Intersect(savedRect).Area))
                .OrderByDescending(candidate => candidate.Area)
                .First();

            if (best.Area > 0)
            {
                return best.Monitor;
            }
        }

        return monitors.FirstOrDefault(monitor => monitor.Bounds.Contains(cursorPosition))
            ?? monitors.FirstOrDefault(monitor => monitor.IsPrimary)
            ?? monitors[0];
    }
}
