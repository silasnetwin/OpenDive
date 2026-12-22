using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

/// <summary>
/// OpenAI chat-completions compatible adapter used by OpenAI, OpenRouter and
/// user-supplied local/remote endpoints.
/// </summary>
public sealed class OpenAiCompatibleProvider : IVisionLanguageProvider
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly string? _apiKey;
    private readonly string _modelId;
    private readonly bool _supportsJsonMode;

    public OpenAiCompatibleProvider(
        HttpClient http,
        AgentProviderKind kind,
        string baseUrl,
        string? apiKey,
        string modelId,
        bool supportsJsonMode = true)
    {
        if (kind is AgentProviderKind.Ollama or AgentProviderKind.Anthropic or AgentProviderKind.Gemini
            or AgentProviderKind.CodexCli)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not an OpenAI-compatible provider.");
        }

        _http = http ?? throw new ArgumentNullException(nameof(http));
        Kind = kind;
        _baseUri = ProviderSupport.NormalizeBaseUri(baseUrl, nameof(baseUrl));
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;
        _modelId = ProviderSupport.RequireModel(modelId);
        _supportsJsonMode = supportsJsonMode;
    }

    public AgentProviderKind Kind { get; }

    public string ProviderId => $"{Kind.ToString().ToLowerInvariant()}:{_modelId}";

    public async Task<ProviderCompletion> CompleteAsync(
        ProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var messages = BuildMessages(request);
        var payload = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(request.ModelId) ? _modelId : request.ModelId,
            ["messages"] = messages,
            ["temperature"] = request.Temperature,
            ["max_tokens"] = request.MaxOutputTokens,
        };
        if (_supportsJsonMode)
        {
            payload["response_format"] = new { type = "json_object" };
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(_baseUri, "chat/completions"))
        {
            Content = JsonContent.Create(payload),
        };
        if (_apiKey is not null)
        {
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        if (Kind == AgentProviderKind.OpenRouter)
        {
            httpRequest.Headers.TryAddWithoutValidation("X-Title", "OpenDive");
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(httpRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new ProviderConfigurationException(
                $"{Kind} is not reachable at {_baseUri}.",
                exception);
        }

        using (response)
        {
            var body = await ProviderSupport
                .ReadSuccessfulBodyAsync(response, Kind.ToString(), cancellationToken)
                .ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            var choices = document.RootElement.GetProperty("choices");
            var content = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ProviderConfigurationException($"{Kind} returned an empty message.");
            }

            return new ProviderCompletion(
                content,
                payload["model"]?.ToString());
        }
    }

    private static List<Dictionary<string, object?>> BuildMessages(ProviderRequest request)
    {
        var lastUser = request.Messages
            .Select((message, index) => (message, index))
            .Where(item => item.message.Role == AgentMessageRole.User)
            .Select(item => item.index)
            .LastOrDefault(-1);
        var messages = new List<Dictionary<string, object?>>(request.Messages.Count);
        for (var index = 0; index < request.Messages.Count; index++)
        {
            var message = request.Messages[index];
            var role = message.Role switch
            {
                AgentMessageRole.System => "system",
                AgentMessageRole.Assistant => "assistant",
                AgentMessageRole.Tool => "tool",
                _ => "user",
            };
            if (index == lastUser && request.Images.Count > 0)
            {
                var content = new List<object>
                {
                    new { type = "text", text = message.Content },
                };
                content.AddRange(request.Images.Select(image => (object)new
                {
                    type = "image_url",
                    image_url = new { url = ProviderSupport.DataUri(image) },
                }));
                messages.Add(new Dictionary<string, object?>
                {
                    ["role"] = role,
                    ["content"] = content,
                });
            }
            else
            {
                messages.Add(new Dictionary<string, object?>
                {
                    ["role"] = role,
                    ["content"] = message.Content,
                });
            }
        }

        return messages;
    }
}
