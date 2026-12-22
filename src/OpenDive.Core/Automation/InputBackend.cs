using OpenDive.Core.Display;

namespace OpenDive.Core.Automation;

public enum InputSpeedProfile
{
    Cautious,
    Balanced,
    Fast,
}

public sealed record InputMotionOptions(
    InputSpeedProfile Speed,
    bool Humanize,
    double CurveIntensity = 0.2);

/// <summary>
/// Platform input abstraction. Implementations must mark injected events so the
/// user-input monitor can distinguish them from real user activity.
/// </summary>
public interface IInputBackend
{
    Task MovePointerAsync(
        ScreenPoint point,
        InputMotionOptions options,
        CancellationToken cancellationToken = default);

    Task ClickAsync(
        PointerButton button,
        int clickCount,
        CancellationToken cancellationToken = default);

    Task DragAsync(
        ScreenPoint start,
        ScreenPoint end,
        PointerButton button,
        InputMotionOptions options,
        CancellationToken cancellationToken = default);

    Task TypeTextAsync(string text, CancellationToken cancellationToken = default);

    Task PressKeyAsync(string key, CancellationToken cancellationToken = default);

    Task ScrollAsync(int delta, CancellationToken cancellationToken = default);

    Task ReleaseAllAsync();
}
