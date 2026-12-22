using OpenDive.Core.Display;

namespace OpenDive.Core.Perception;

public sealed record UiCaptureOptions
{
    public int MaxDepth { get; init; } = 20;

    public int MaxNodes { get; init; } = 400;

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(2);

    public bool ForegroundWindowOnly { get; init; } = true;

    public int MaxNameLength { get; init; } = 512;

    public int MaxValueLength { get; init; } = 2048;
}

public sealed record UiElementSnapshot(
    string Id,
    string? ParentId,
    int Depth,
    string ControlType,
    string? Name,
    string? AutomationId,
    ScreenRect Bounds,
    bool IsEnabled,
    bool IsOffscreen,
    bool IsPassword,
    string? Value,
    IReadOnlyList<string> SupportedPatterns,
    int ProcessId,
    long NativeWindowHandle,
    string? RuntimeId);

public sealed record UiTreeSnapshot(
    DateTimeOffset CapturedAt,
    string? WindowTitle,
    int ProcessId,
    string? ProcessName,
    long ForegroundWindowHandle,
    IReadOnlyList<UiElementSnapshot> Elements,
    bool Truncated,
    bool TimedOut,
    bool HadErrors,
    TimeSpan Elapsed);

public interface IUiAutomationService : IDisposable
{
    Task<UiTreeSnapshot> CaptureAsync(UiCaptureOptions options, CancellationToken cancellationToken = default);
}
