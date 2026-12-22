using OpenDive.Core.Display;

namespace OpenDive.Core.Perception;

public sealed record UiCaptureOptions
{
    public int MaxDepth { get; init; } = 20;

    public int MaxNodes { get; init; } = 400;

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(2);

    public bool ForegroundWindowOnly { get; init; } = true;

    /// <summary>Optional explicit top-level window handle, used by Background mode.</summary>
    public long? WindowHandle { get; init; }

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
    long RootWindowHandle,
    IReadOnlyList<UiElementSnapshot> Elements,
    bool Truncated,
    bool TimedOut,
    bool HadErrors,
    TimeSpan Elapsed);

public enum UiActionKind
{
    Focus,
    Invoke,
    SetValue,
    Toggle,
    Select,
}

public sealed record UiActionRequest(
    string RuntimeId,
    UiActionKind Kind,
    string? Value = null,
    long? ExpectedWindowHandle = null);

public sealed record UiActionResult(bool Success, string Message);

public interface IUiAutomationService : IDisposable
{
    Task<UiTreeSnapshot> CaptureAsync(UiCaptureOptions options, CancellationToken cancellationToken = default);

    Task<UiActionResult> PerformAsync(UiActionRequest request, CancellationToken cancellationToken = default);
}
