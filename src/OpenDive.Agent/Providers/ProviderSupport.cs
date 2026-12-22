using System.Diagnostics;
using System.Text;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

public sealed class ProviderConfigurationException : Exception
{
    public ProviderConfigurationException(string message)
        : base(message)
    {
    }

    public ProviderConfigurationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public static class ProviderSecretNames
{
    public const string OpenAi = "provider.openai.apiKey";
    public const string Anthropic = "provider.anthropic.apiKey";
    public const string Gemini = "provider.gemini.apiKey";
    public const string OpenRouter = "provider.openrouter.apiKey";
    public const string Custom = "provider.custom.apiKey";

    public static string For(AgentProviderKind kind) => kind switch
    {
        AgentProviderKind.OpenAI => OpenAi,
        AgentProviderKind.Anthropic => Anthropic,
        AgentProviderKind.Gemini => Gemini,
        AgentProviderKind.OpenRouter => OpenRouter,
        AgentProviderKind.CustomOpenAI => Custom,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This provider has no API key."),
    };
}

public sealed record ProcessRunRequest(
    string FileName,
    string Arguments,
    string StandardInput,
    TimeSpan Timeout);

public sealed record ProcessRunResult(int ExitCode, string StandardOutput, string StandardError);

public interface IProcessRunner
{
    Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default);
}

public sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<ProcessRunResult> RunAsync(
        ProcessRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            Arguments = request.Arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new ProviderConfigurationException($"Could not start '{request.FileName}'.");
        }

        await process.StandardInput.WriteAsync(request.StandardInput).ConfigureAwait(false);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(request.Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process already exited.
            }

            throw;
        }

        return new ProcessRunResult(
            process.ExitCode,
            await stdout.ConfigureAwait(false),
            await stderr.ConfigureAwait(false));
    }
}

internal static class ProviderSupport
{
    public static Uri NormalizeBaseUri(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ProviderConfigurationException($"{parameterName} is required.");
        }

        var normalized = value.TrimEnd('/') + "/";
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
        {
            throw new ProviderConfigurationException($"{parameterName} is not a valid absolute URL.");
        }

        return uri;
    }

    public static string RequireModel(string? model) =>
        string.IsNullOrWhiteSpace(model)
            ? throw new ProviderConfigurationException("A model id is required in the provider settings.")
            : model.Trim();

    public static string DataUri(Core.Perception.EncodedImage image) =>
        $"data:{image.MediaType};base64,{Convert.ToBase64String(image.Data)}";

    public static string Base64(Core.Perception.EncodedImage image) =>
        Convert.ToBase64String(image.Data);

    public static string Truncate(string value, int maximum = 1200) =>
        value.Length <= maximum ? value : value[..maximum] + "…";

    public static async Task<string> ReadSuccessfulBodyAsync(
        HttpResponseMessage response,
        string provider,
        CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new ProviderConfigurationException(
                $"{provider} returned HTTP {(int)response.StatusCode}: {Truncate(body)}");
        }

        return body;
    }
}
