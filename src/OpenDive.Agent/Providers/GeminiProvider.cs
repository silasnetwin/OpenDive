using System.Net.Http.Json;
using System.Text.Json;
using OpenDive.Core.Agent;

namespace OpenDive.Agent.Providers;

public sealed class GeminiProvider : IVisionLanguageProvider
{
    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly string _apiKey;
    private readonly string _modelId;

    public GeminiProvider(HttpClient http, string baseUrl, string apiKey, string modelId)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUri = ProviderSupport.NormalizeBaseUri(baseUrl, nameof(baseUrl));
        _apiKey = string.IsNullOrWhiteSpace(apiKey)
            ? throw new ProviderConfigurationException("The Gemini API key is missing.")
            : apiKey;
        _modelId = ProviderSupport.RequireModel(modelId);
    }

    public AgentProviderKind Kind => AgentProviderKind.Gemini;

    public string ProviderId => $"gemini:{_modelId}";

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
        var model = string.IsNullOrWhiteSpace(request.ModelId) ? _modelId : request.ModelId;
        var payload = new Dictionary<string, object?>
        {
            ["contents"] = BuildContents(request),
            ["generationConfig"] = new
            {
                temperature = request.Temperature,
                maxOutputTokens = request.MaxOutputTokens,
                responseMimeType = "application/json",
            },
        };
        if (!string.IsNullOrWhiteSpace(system))
        {
            payload["systemInstruction"] = new
            {
                parts = new[] { new { text = system } },
            };
        }

        var endpoint = new Uri(
            _baseUri,
            $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(_apiKey)}");
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync(endpoint, JsonContent.Create(payload), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new ProviderConfigurationException("Gemini is not reachable.", exception);
        }

        using (response)
        {
            var body = await ProviderSupport
                .ReadSuccessfulBodyAsync(response, "Gemini", cancellationToken)
                .ConfigureAwait(false);
            using var document = JsonDocument.Parse(body);
            var content = document.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")
                .EnumerateArray()
                .Select(part => part.TryGetProperty("text", out var text) ? text.GetString() : null)
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ProviderConfigurationException("Gemini returned an empty message.");
            }

            return new ProviderCompletion(content, model);
        }
    }

    private static List<Dictionary<string, object?>> BuildContents(ProviderRequest request)
    {
        var nonSystem = request.Messages
            .Where(message => message.Role != AgentMessageRole.System)
            .ToArray();
        var lastUser = nonSystem
            .Select((message, index) => (message, index))
            .Where(item => item.message.Role == AgentMessageRole.User)
            .Select(item => item.index)
            .LastOrDefault(-1);
        var contents = new List<Dictionary<string, object?>>(nonSystem.Length);
        for (var index = 0; index < nonSystem.Length; index++)
        {
            var message = nonSystem[index];
            var parts = new List<object> { new { text = message.Content } };
            if (index == lastUser)
            {
                parts.AddRange(request.Images.Select(image => (object)new
                {
                    inlineData = new
                    {
                        mimeType = image.MediaType,
                        data = ProviderSupport.Base64(image),
                    },
                }));
            }

            contents.Add(new Dictionary<string, object?>
            {
                ["role"] = message.Role == AgentMessageRole.Assistant ? "model" : "user",
                ["parts"] = parts,
            });
        }

        return contents;
    }
}
