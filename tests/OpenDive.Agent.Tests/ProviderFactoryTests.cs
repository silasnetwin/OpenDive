using System.Net.Http;
using OpenDive.Agent.Providers;
using OpenDive.Core.Agent;
using OpenDive.Core.Settings;

namespace OpenDive.Agent.Tests;

public sealed class ProviderFactoryTests
{
    private readonly FakeSecretStore _secrets = new();
    private readonly ProviderFactory _factory;

    public ProviderFactoryTests()
    {
        _factory = new ProviderFactory(
            new HttpClient(new RecordingHttpHandler("{}")),
            _secrets,
            new FakeProcessRunner());
    }

    [Fact]
    public async Task Create_Ollama_ReturnsOllamaProvider()
    {
        var provider = await _factory.CreateAsync(new AgentSettings
        {
            ActiveProvider = AgentProviderKind.Ollama,
            OllamaModel = "qwen2.5vl:7b",
        });

        Assert.IsType<OllamaProvider>(provider);
        Assert.Equal(AgentProviderKind.Ollama, provider.Kind);
    }

    [Fact]
    public async Task Create_CloudWithoutSecret_Throws()
    {
        var exception = await Assert.ThrowsAsync<ProviderConfigurationException>(
            () => _factory.CreateAsync(new AgentSettings
            {
                ActiveProvider = AgentProviderKind.OpenAI,
                CloudModel = "gpt-4o",
            }));

        Assert.Contains("API key", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_CloudWithSecret_UsesStoredKey()
    {
        _secrets.Values[ProviderSecretNames.OpenAi] = "sk-stored";

        var provider = await _factory.CreateAsync(new AgentSettings
        {
            ActiveProvider = AgentProviderKind.OpenAI,
            CloudModel = "gpt-4o",
        });

        Assert.IsType<OpenAiCompatibleProvider>(provider);
        Assert.Equal("openai:gpt-4o", provider.ProviderId);
    }

    [Fact]
    public async Task Create_CustomWithoutBaseUrl_Throws()
    {
        await Assert.ThrowsAsync<ProviderConfigurationException>(
            () => _factory.CreateAsync(new AgentSettings
            {
                ActiveProvider = AgentProviderKind.CustomOpenAI,
                CloudModel = "local-model",
            }));
    }

    [Fact]
    public async Task Create_CodexCli_ReturnsCodexProvider()
    {
        var provider = await _factory.CreateAsync(new AgentSettings
        {
            ActiveProvider = AgentProviderKind.CodexCli,
        });

        Assert.IsType<CodexCliProvider>(provider);
    }

    [Fact]
    public void CreateOllamaDiscovery_ReturnsDiscovery()
    {
        var discovery = _factory.CreateOllamaDiscovery(new AgentSettings());

        Assert.IsType<OllamaModelDiscovery>(discovery);
    }

    [Fact]
    public async Task Create_UnsupportedProvider_Throws()
    {
        await Assert.ThrowsAsync<ProviderConfigurationException>(
            () => _factory.CreateAsync(new AgentSettings
            {
                ActiveProvider = (AgentProviderKind)99,
            }));
    }
}
