using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

public sealed class AnthropicProvider : IVisionLanguageProvider
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly string _apiKey;
    private readonly string _modelId;

    public AnthropicProvider(HttpClient http, string baseUrl, string apiKey, string modelId)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUri = ProviderSupport.NormalizeBaseUri(baseUrl, nameof(baseUrl));
        _apiKey = string.IsNullOrWhiteSpace(apiKey)
            ? throw new ProviderConfigurationException("The Anthropic API key is missing.")
            : apiKey;
        _modelId = ProviderSupport.RequireModel(modelId);
    }

    public AgentProviderKind Kind => AgentProviderKind.Anthropic;

    public string ProviderId => $"anthropic:{_modelId}";

    public async Task<ProviderCompletion> CompleteAsync(
        ProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var system = string.Join(
            "\n\n",
            request.Messages
                .Where(message => message.Role == AgentMessageRole.System)
                .Select(message => message.Content));
        var messages = BuildMessages(request);
        var payload = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(request.ModelId) ? _modelId : request.ModelId,
            ["max_tokens"] = request.MaxOutputTokens,
            ["temperature"] = request.Temperature,
            ["messages"] = messages,
        };
        if (!string.IsNullOrWhiteSpace(system))
        {
            payload["system"] = system;
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(_baseUri, "v1/messages"))
        {
            Content = JsonContent.Create(payload),
        };
        httpRequest.Headers.TryAddWithoutValidation("x-api-key", _apiKey);
        httpRequest.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(httpRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new ProviderConfigurationException("Anthropic is not reachable.", exception);
        }

        using (response)
        {
            var body = await ProviderSupport
                .ReadSuccessfulBodyAsync(response, "Anthropic", cancellationToken)
                .ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            var content = document.RootElement
                .GetProperty("content")
                .EnumerateArray()
                .Where(block => block.TryGetProperty("type", out var type) && type.GetString() == "text")
                .Select(block => block.GetProperty("text").GetString())
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ProviderConfigurationException("Anthropic returned an empty message.");
            }

            return new ProviderCompletion(content, payload["model"]?.ToString());
        }
    }

    private static List<Dictionary<string, object?>> BuildMessages(ProviderRequest request)
    {
        var nonSystem = request.Messages
            .Where(message => message.Role != AgentMessageRole.System)
            .ToArray();
        var lastUser = nonSystem
            .Select((message, index) => (message, index))
            .Where(item => item.message.Role == AgentMessageRole.User)
            .Select(item => item.index)
            .LastOrDefault(-1);
        var messages = new List<Dictionary<string, object?>>(nonSystem.Length);
        for (var index = 0; index < nonSystem.Length; index++)
        {
            var message = nonSystem[index];
            var role = message.Role == AgentMessageRole.Assistant ? "assistant" : "user";
            if (index == lastUser && request.Images.Count > 0)
            {
                var blocks = new List<object>
                {
                    new { type = "text", text = message.Content },
                };
                blocks.AddRange(request.Images.Select(image => (object)new
                {
                    type = "image",
                    source = new
                    {
                        type = "base64",
                        media_type = image.MediaType,
                        data = ProviderSupport.Base64(image),
                    },
                }));
                messages.Add(new Dictionary<string, object?>
                {
                    ["role"] = role,
                    ["content"] = blocks,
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
