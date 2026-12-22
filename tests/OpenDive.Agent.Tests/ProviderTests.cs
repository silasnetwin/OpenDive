using System.Net;
using System.Net.Http;
using System.Text.Json;
using OpenDive.Agent.Providers;
using OpenDive.Core.Agent;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Tests;

public sealed class ProviderTests
{
    private static readonly EncodedImage Image = new("image/png", 2, 2, [9, 8, 7]);

    [Fact]
    public async Task Ollama_SendsImageOnLastUserMessage()
    {
        var handler = new RecordingHttpHandler(
            """{ "message": { "content": "{\"summary\":\"ok\"}" } }""");
        var provider = new OllamaProvider(new HttpClient(handler), "http://localhost:11434/", "qwen2.5vl:7b");

        var completion = await provider.CompleteAsync(Request());

        Assert.Equal("{\"summary\":\"ok\"}", completion.Text);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://localhost:11434/api/chat", request.Uri?.ToString());
        using var payload = JsonDocument.Parse(request.Body);
        Assert.Equal("qwen2.5vl:7b", payload.RootElement.GetProperty("model").GetString());
        Assert.False(payload.RootElement.GetProperty("stream").GetBoolean());
        var messages = payload.RootElement.GetProperty("messages");
        var last = messages[messages.GetArrayLength() - 1];
        Assert.Equal("user", last.GetProperty("role").GetString());
        Assert.Equal(Convert.ToBase64String(Image.Data), last.GetProperty("images")[0].GetString());
    }

    [Fact]
    public async Task OllamaDiscovery_ParsesTags()
    {
        var handler = new RecordingHttpHandler(
            """{ "models": [ { "name": "qwen2.5vl:7b", "size": 1234 }, { "name": "llama3" } ] }""");
        var discovery = new OllamaModelDiscovery(new HttpClient(handler), "http://localhost:11434");

        var models = await discovery.ListModelsAsync();

        Assert.Equal(2, models.Count);
        Assert.Equal("qwen2.5vl:7b", models[0].Id);
        Assert.Equal(1234, models[0].SizeBytes);
        Assert.Null(models[1].SizeBytes);
        Assert.Equal("http://localhost:11434/api/tags", handler.Requests[0].Uri?.ToString());
    }

    [Fact]
    public async Task OpenAiCompatible_SendsBearerAndDataUri()
    {
        var handler = new RecordingHttpHandler(
            """{ "choices": [ { "message": { "content": "{\"summary\":\"ok\"}" } } ] }""");
        var provider = new OpenAiCompatibleProvider(
            new HttpClient(handler),
            AgentProviderKind.OpenAI,
            "https://api.openai.com/v1",
            "sk-test",
            "gpt-4o");

        await provider.CompleteAsync(Request());

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer sk-test", request.Headers["Authorization"][0]);
        using var payload = JsonDocument.Parse(request.Body);
        Assert.Equal("json_object", payload.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        var messages = payload.RootElement.GetProperty("messages");
        var content = messages[messages.GetArrayLength() - 1].GetProperty("content");
        Assert.Equal("text", content[0].GetProperty("type").GetString());
        Assert.StartsWith("data:image/png;base64,", content[1].GetProperty("image_url").GetProperty("url").GetString());
    }

    [Fact]
    public async Task OpenAiCompatible_HttpError_ThrowsWithStatusAndBody()
    {
        var handler = new RecordingHttpHandler("unauthorized", HttpStatusCode.Unauthorized);
        var provider = new OpenAiCompatibleProvider(
            new HttpClient(handler),
            AgentProviderKind.OpenAI,
            "https://api.openai.com/v1",
            "sk-test",
            "gpt-4o");

        var exception = await Assert.ThrowsAsync<ProviderConfigurationException>(() => provider.CompleteAsync(Request()));
        Assert.Contains("401", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Anthropic_SendsKeyVersionSystemAndImageBlock()
    {
        var handler = new RecordingHttpHandler(
            """{ "content": [ { "type": "text", "text": "{\"summary\":\"ok\"}" } ] }""");
        var provider = new AnthropicProvider(
            new HttpClient(handler),
            "https://api.anthropic.com",
            "anthropic-key",
            "claude-sonnet-4");

        await provider.CompleteAsync(Request());

        var request = Assert.Single(handler.Requests);
        Assert.Equal("anthropic-key", request.Headers["x-api-key"][0]);
        Assert.Equal("2023-06-01", request.Headers["anthropic-version"][0]);
        using var payload = JsonDocument.Parse(request.Body);
        Assert.Equal("system prompt", payload.RootElement.GetProperty("system").GetString());
        var anthropicMessages = payload.RootElement.GetProperty("messages");
        var last = anthropicMessages[anthropicMessages.GetArrayLength() - 1];
        Assert.Equal("user", last.GetProperty("role").GetString());
        Assert.Equal("image", last.GetProperty("content")[1].GetProperty("type").GetString());
        Assert.Equal("image/png", last.GetProperty("content")[1].GetProperty("source").GetProperty("media_type").GetString());
    }

    [Fact]
    public async Task Gemini_UsesModelKeyUrlAndInlineData()
    {
        var handler = new RecordingHttpHandler(
            """
            { "candidates": [ { "content": { "parts": [ { "text": "{\"summary\":\"ok\"}" } ] } } ] }
            """);
        var provider = new GeminiProvider(
            new HttpClient(handler),
            "https://generativelanguage.googleapis.com",
            "gemini-key",
            "gemini-2.5-pro");

        await provider.CompleteAsync(Request());

        var request = Assert.Single(handler.Requests);
        Assert.Contains("models/gemini-2.5-pro:generateContent", request.Uri?.ToString(), StringComparison.Ordinal);
        Assert.Contains("key=gemini-key", request.Uri?.ToString(), StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(request.Body);
        Assert.Equal("system prompt", payload.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
        var contents = payload.RootElement.GetProperty("contents");
        var last = contents[contents.GetArrayLength() - 1];
        Assert.Equal("user", last.GetProperty("role").GetString());
        Assert.Equal("image/png", last.GetProperty("parts")[1].GetProperty("inlineData").GetProperty("mimeType").GetString());
    }

    [Fact]
    public async Task CodexCli_RunsProcessAndReturnsStdout()
    {
        var runner = new FakeProcessRunner { Result = new ProcessRunResult(0, "  {\"summary\":\"ok\"}  ", string.Empty) };
        var provider = new CodexCliProvider(runner, "codex", "exec -");

        var completion = await provider.CompleteAsync(Request());

        Assert.Equal("{\"summary\":\"ok\"}", completion.Text);
        var request = Assert.Single(runner.Requests);
        Assert.Equal("codex", request.FileName);
        Assert.Contains("SYSTEM:", request.StandardInput, StringComparison.Ordinal);
        Assert.Contains("USER:", request.StandardInput, StringComparison.Ordinal);
        Assert.Contains("Images omitted", request.StandardInput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CodexCli_NonZeroExit_Throws()
    {
        var runner = new FakeProcessRunner { Result = new ProcessRunResult(2, string.Empty, "boom") };
        var provider = new CodexCliProvider(runner, "codex", "exec -");

        var exception = await Assert.ThrowsAsync<ProviderConfigurationException>(() => provider.CompleteAsync(Request()));
        Assert.Contains("boom", exception.Message, StringComparison.Ordinal);
    }

    private static ProviderRequest Request() =>
        new(
            string.Empty,
            [
                new AgentMessage(AgentMessageRole.System, "system prompt"),
                new AgentMessage(AgentMessageRole.User, "user prompt"),
            ],
            [Image],
            JsonSchema: null,
            Temperature: 0.1,
            MaxOutputTokens: 512);
}
