using System.Net.Http.Json;
using System.Text.Json;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

/// <summary>
/// Local-first provider using Ollama's native chat API with image attachments.
/// </summary>
public sealed class OllamaProvider : IVisionLanguageProvider
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly string _modelId;

    public OllamaProvider(HttpClient http, string baseUrl, string modelId)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUri = ProviderSupport.NormalizeBaseUri(baseUrl, nameof(baseUrl));
        _modelId = ProviderSupport.RequireModel(modelId);
    }

    public AgentProviderKind Kind => AgentProviderKind.Ollama;

    public string ProviderId => $"ollama:{_modelId}";

    public async Task<ProviderCompletion> CompleteAsync(
        ProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var messages = BuildMessages(request);
        var payload = new
        {
            model = string.IsNullOrWhiteSpace(request.ModelId) ? _modelId : request.ModelId,
            messages,
            stream = false,
            format = "json",
            // OpenDive consumes only the JSON decision, never reasoning text.
            think = false,
            options = new
            {
                temperature = request.Temperature,
                num_predict = request.MaxOutputTokens,
            },
        };

        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync(
                new Uri(_baseUri, "api/chat"),
                JsonContent.Create(payload),
                cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new ProviderConfigurationException(
                $"Ollama is not reachable at {_baseUri}. Start it with 'ollama serve'.",
                exception);
        }

        using (response)
        {
            var body = await ProviderSupport
                .ReadSuccessfulBodyAsync(response, "Ollama", cancellationToken)
                .ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            var content = document.RootElement
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ProviderConfigurationException("Ollama returned an empty message.");
            }

            return new ProviderCompletion(content, payload.model);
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
            var item = new Dictionary<string, object?>
            {
                ["role"] = message.Role switch
                {
                    AgentMessageRole.System => "system",
                    AgentMessageRole.Assistant => "assistant",
                    AgentMessageRole.Tool => "tool",
                    _ => "user",
                },
                ["content"] = message.Content,
            };
            if (index == lastUser && request.Images.Count > 0)
            {
                item["images"] = request.Images
                    .Select(ProviderSupport.Base64)
                    .ToArray();
            }

            messages.Add(item);
        }

        return messages;
    }
}

public sealed class OllamaModelDiscovery : IModelDiscovery
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;

    public OllamaModelDiscovery(HttpClient http, string baseUrl)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUri = ProviderSupport.NormalizeBaseUri(baseUrl, nameof(baseUrl));
    }

    public async Task<IReadOnlyList<ModelDescriptor>> ListModelsAsync(
        CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(new Uri(_baseUri, "api/tags"), cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new ProviderConfigurationException(
                $"Ollama is not reachable at {_baseUri}. Start it with 'ollama serve'.",
                exception);
        }

        using (response)
        {
            var body = await ProviderSupport
                .ReadSuccessfulBodyAsync(response, "Ollama", cancellationToken)
                .ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("models", out var models)
                || models.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return models
                .EnumerateArray()
                .Select(model =>
                {
                    var name = model.TryGetProperty("name", out var nameElement)
                        ? nameElement.GetString() ?? "unknown"
                        : "unknown";
                    var size = model.TryGetProperty("size", out var sizeElement)
                        && sizeElement.TryGetInt64(out var bytes)
                            ? bytes
                            : (long?)null;
                    return new ModelDescriptor(name, name, "Ollama", size);
                })
                .ToArray();
        }
    }
}
