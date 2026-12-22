using System.Text;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

/// <summary>
/// Optional bridge to a locally installed Codex CLI. It is text-only, so the agent's
/// UIA digest remains the model's window into the desktop.
/// </summary>
public sealed class CodexCliProvider : IVisionLanguageProvider
{
    private readonly IProcessRunner _processRunner;
    private readonly string _command;
    private readonly string _arguments;
    private readonly string _modelId;

    public CodexCliProvider(
        IProcessRunner processRunner,
        string command,
        string arguments,
        string modelId = "codex-cli")
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _command = string.IsNullOrWhiteSpace(command)
            ? throw new ProviderConfigurationException("The Codex CLI command is missing.")
            : command;
        _arguments = arguments ?? string.Empty;
        _modelId = modelId;
    }

    public AgentProviderKind Kind => AgentProviderKind.CodexCli;

    public string ProviderId => $"codex-cli:{_modelId}";

    public async Task<ProviderCompletion> CompleteAsync(
        ProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var prompt = BuildPrompt(request);
        var result = await _processRunner.RunAsync(
            new ProcessRunRequest(
                _command,
                _arguments,
                prompt,
                TimeSpan.FromMinutes(3)),
            cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new ProviderConfigurationException(
                $"Codex CLI exited with code {result.ExitCode}: {ProviderSupport.Truncate(result.StandardError)}");
        }

        var text = result.StandardOutput.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ProviderConfigurationException("Codex CLI returned an empty answer.");
        }

        return new ProviderCompletion(text, _modelId);
    }

    private static string BuildPrompt(ProviderRequest request)
    {
        var builder = new StringBuilder();
        if (request.Images.Count > 0)
        {
            builder.AppendLine(
                "[Images omitted: the Codex CLI adapter is text-only. Use the UI Automation digest.]");
            builder.AppendLine();
        }

        foreach (var message in request.Messages)
        {
            builder.Append(message.Role.ToString().ToUpperInvariant());
            builder.AppendLine(":");
            builder.AppendLine(message.Content);
            builder.AppendLine();
        }

        return builder.ToString();
    }
}
