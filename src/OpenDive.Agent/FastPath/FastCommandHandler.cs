using System.Diagnostics;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.FastPath;

public interface IProcessLauncher
{
    Task LaunchAsync(string target, CancellationToken cancellationToken = default);
}

public sealed class ShellProcessLauncher : IProcessLauncher
{
    public Task LaunchAsync(string target, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        cancellationToken.ThrowIfCancellationRequested();
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        return Task.CompletedTask;
    }
}

/// <summary>
/// Executes unambiguous local commands without an LLM call.
/// </summary>
public sealed class FastCommandHandler : IFastCommandHandler
{
    private readonly FastCommandParser _parser;
    private readonly AppCatalog _appCatalog;
    private readonly IProcessLauncher _processLauncher;
    private readonly Core.Automation.IInputBackend _input;

    public FastCommandHandler(
        FastCommandParser parser,
        AppCatalog appCatalog,
        IProcessLauncher processLauncher,
        Core.Automation.IInputBackend input)
    {
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _appCatalog = appCatalog ?? throw new ArgumentNullException(nameof(appCatalog));
        _processLauncher = processLauncher ?? throw new ArgumentNullException(nameof(processLauncher));
        _input = input ?? throw new ArgumentNullException(nameof(input));
    }

    public async Task<FastCommandResult> TryHandleAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (!_parser.TryParse(input, out var command) || command is null)
        {
            return FastCommandResult.NotHandled;
        }

        try
        {
            switch (command.Kind)
            {
                case FastCommandKind.LaunchApp:
                    var match = _appCatalog.Resolve(command.AppName ?? string.Empty);
                    if (match.IsAmbiguous)
                    {
                        return FastCommandResult.Clarify(
                            "Welche App meinst du?",
                            match.Matches.Select(entry => entry.DisplayName).ToArray());
                    }

                    if (match.Best is not { } app)
                    {
                        return FastCommandResult.NotHandled;
                    }

                    await _processLauncher.LaunchAsync(app.LaunchTarget, cancellationToken).ConfigureAwait(false);
                    return FastCommandResult.Ok($"Öffne {app.DisplayName}.");
                case FastCommandKind.Scroll:
                    await _input.ScrollAsync(command.ScrollDelta, cancellationToken).ConfigureAwait(false);
                    return FastCommandResult.Ok(
                        command.ScrollDelta > 0 ? "Scrolle nach oben." : "Scrolle nach unten.");
                case FastCommandKind.PressKey:
                    await _input.PressKeyAsync(command.Key!, cancellationToken).ConfigureAwait(false);
                    return FastCommandResult.Ok($"Drücke {command.Key}.");
                case FastCommandKind.WindowAction:
                    var key = command.WindowAction == "Minimize" ? "Win+Down" : "Win+Up";
                    await _input.PressKeyAsync(key, cancellationToken).ConfigureAwait(false);
                    return FastCommandResult.Ok(
                        command.WindowAction == "Minimize" ? "Minimiere Fenster." : "Maximiere Fenster.");
                default:
                    return FastCommandResult.NotHandled;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return FastCommandResult.Failed($"Schnellbefehl fehlgeschlagen: {exception.Message}");
        }
    }
}
