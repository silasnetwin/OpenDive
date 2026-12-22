using OpenDive.Core.Agent;
using OpenDive.Core.Settings;

namespace OpenDive.Agent.Providers;

public sealed class ProviderFactory
{
    private readonly HttpClient _http;
    private readonly ISecretStore _secretStore;
    private readonly IProcessRunner _processRunner;

    public ProviderFactory(HttpClient http, ISecretStore secretStore, IProcessRunner processRunner)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _secretStore = secretStore ?? throw new ArgumentNullException(nameof(secretStore));
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
    }

    public async Task<IVisionLanguageProvider> CreateAsync(
        AgentSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        switch (settings.ActiveProvider)
        {
            case AgentProviderKind.Ollama:
                return new OllamaProvider(_http, settings.OllamaBaseUrl, settings.OllamaModel);
            case AgentProviderKind.OpenAI:
                return new OpenAiCompatibleProvider(
                    _http,
                    AgentProviderKind.OpenAI,
                    "https://api.openai.com/v1",
                    await RequireSecretAsync(AgentProviderKind.OpenAI, cancellationToken).ConfigureAwait(false),
                    settings.CloudModel);
            case AgentProviderKind.OpenRouter:
                return new OpenAiCompatibleProvider(
                    _http,
                    AgentProviderKind.OpenRouter,
                    "https://openrouter.ai/api/v1",
                    await RequireSecretAsync(AgentProviderKind.OpenRouter, cancellationToken).ConfigureAwait(false),
                    settings.CloudModel);
            case AgentProviderKind.CustomOpenAI:
                if (string.IsNullOrWhiteSpace(settings.CustomBaseUrl))
                {
                    throw new ProviderConfigurationException(
                        "CustomBaseUrl is required for a custom OpenAI-compatible provider.");
                }

                return new OpenAiCompatibleProvider(
                    _http,
                    AgentProviderKind.CustomOpenAI,
                    settings.CustomBaseUrl,
                    await _secretStore.GetAsync(ProviderSecretNames.Custom, cancellationToken).ConfigureAwait(false),
                    settings.CloudModel,
                    supportsJsonMode: false);
            case AgentProviderKind.Anthropic:
                return new AnthropicProvider(
                    _http,
                    "https://api.anthropic.com",
                    await RequireSecretAsync(AgentProviderKind.Anthropic, cancellationToken).ConfigureAwait(false),
                    settings.CloudModel);
            case AgentProviderKind.Gemini:
                return new GeminiProvider(
                    _http,
                    "https://generativelanguage.googleapis.com",
                    await RequireSecretAsync(AgentProviderKind.Gemini, cancellationToken).ConfigureAwait(false),
                    settings.CloudModel);
            case AgentProviderKind.CodexCli:
                return new CodexCliProvider(
                    _processRunner,
                    settings.CodexCommand,
                    settings.CodexArguments);
            default:
                throw new ProviderConfigurationException(
                    $"Provider '{settings.ActiveProvider}' is not supported.");
        }
    }

    public IModelDiscovery CreateOllamaDiscovery(AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new OllamaModelDiscovery(_http, settings.OllamaBaseUrl);
    }

    private async Task<string> RequireSecretAsync(
        AgentProviderKind kind,
        CancellationToken cancellationToken)
    {
        var secret = await _secretStore
            .GetAsync(ProviderSecretNames.For(kind), cancellationToken)
            .ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(secret)
            ? throw new ProviderConfigurationException(
                $"No API key is stored for {kind}. Add it in the provider settings.")
            : secret;
    }
}
