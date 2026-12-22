using System.Net;
using System.Net.Http;
using System.Text;

namespace OpenDive.Agent.Tests;

internal sealed record RecordedRequest(
    HttpMethod Method,
    Uri? Uri,
    IReadOnlyDictionary<string, string[]> Headers,
    string Body);

/// <summary>
/// Records every outgoing request and answers with a supplied response factory.
/// Request data is copied because providers dispose their HttpRequestMessage.
/// </summary>
internal sealed class RecordingHttpHandler : HttpMessageHandler
{
    private readonly Func<RecordedRequest, HttpResponseMessage> _respond;

    public RecordingHttpHandler(Func<RecordedRequest, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    public RecordingHttpHandler(string responseBody, HttpStatusCode status = HttpStatusCode.OK)
        : this(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
        })
    {
    }

    public List<RecordedRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(
            header => header.Key,
            header => header.Value.ToArray(),
            StringComparer.OrdinalIgnoreCase);
        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key] = header.Value.ToArray();
            }
        }

        var recorded = new RecordedRequest(request.Method, request.RequestUri, headers, body);
        Requests.Add(recorded);
        return _respond(recorded);
    }
}

internal sealed class FakeSecretStore : OpenDive.Core.Agent.ISecretStore
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(Values.GetValueOrDefault(name));

    public Task SetAsync(string name, string value, CancellationToken cancellationToken = default)
    {
        Values[name] = value;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken = default)
    {
        Values.Remove(name);
        return Task.CompletedTask;
    }
}

internal sealed class FakeProcessRunner : OpenDive.Agent.Providers.IProcessRunner
{
    public List<OpenDive.Agent.Providers.ProcessRunRequest> Requests { get; } = [];

    public OpenDive.Agent.Providers.ProcessRunResult Result { get; set; } =
        new(0, "{\"summary\":\"ok\"}", string.Empty);

    public Task<OpenDive.Agent.Providers.ProcessRunResult> RunAsync(
        OpenDive.Agent.Providers.ProcessRunRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.FromResult(Result);
    }
}
