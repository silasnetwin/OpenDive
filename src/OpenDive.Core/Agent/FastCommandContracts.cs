namespace OpenDive.Core.Agent;

public enum FastCommandKind
{
    LaunchApp,
    Scroll,
    PressKey,
    WindowAction,
}

public sealed record FastCommand(
    FastCommandKind Kind,
    string RawText,
    string? AppName = null,
    int ScrollDelta = 0,
    string? Key = null,
    string? WindowAction = null);

public sealed record FastCommandResult(
    bool Handled,
    bool Success,
    string Message,
    bool NeedsClarification = false,
    IReadOnlyList<string>? Candidates = null)
{
    public static FastCommandResult NotHandled { get; } = new(false, false, string.Empty);

    public static FastCommandResult Ok(string message) => new(true, true, message);

    public static FastCommandResult Clarify(string message, IReadOnlyList<string> candidates) =>
        new(true, false, message, NeedsClarification: true, Candidates: candidates);

    public static FastCommandResult Failed(string message) => new(true, false, message);
}

public interface IFastCommandHandler
{
    Task<FastCommandResult> TryHandleAsync(string input, CancellationToken cancellationToken = default);
}
