using System.Text.Json;

namespace OpenDive.Core.Mcp;

public sealed record McpToolDefinition(string Name, string Description, string InputSchemaJson);

public sealed record McpContent(string Type, string? Text = null, string? Data = null, string? MimeType = null);

public sealed record McpToolResult(bool IsError, IReadOnlyList<McpContent> Content)
{
    public static McpToolResult Text(string text, bool isError = false) =>
        new(isError, [new McpContent("text", Text: text)]);

    public static McpToolResult Image(string mimeType, byte[] data, string? caption = null)
    {
        var content = new List<McpContent>();
        if (!string.IsNullOrEmpty(caption))
        {
            content.Add(new McpContent("text", Text: caption));
        }

        content.Add(new McpContent("image", Data: Convert.ToBase64String(data), MimeType: mimeType));
        return new McpToolResult(false, content);
    }
}

/// <summary>Tools exposed by an MCP server implementation.</summary>
public interface IMcpToolHandler
{
    IReadOnlyList<McpToolDefinition> Tools { get; }

    Task<McpToolResult> CallAsync(
        string name,
        JsonElement arguments,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Minimal, transport-free MCP JSON-RPC handler for stdio servers. It implements
/// initialize, ping, tools/list and tools/call and never writes to the console itself.
/// </summary>
public sealed class McpProtocol
{
    public const string ProtocolVersion = "2024-11-05";
    private readonly IMcpToolHandler _handler;
    private readonly string _serverName;
    private readonly string _serverVersion;

    public McpProtocol(IMcpToolHandler handler, string serverName = "opendive", string? serverVersion = null)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        ArgumentException.ThrowIfNullOrWhiteSpace(serverName);
        _serverName = serverName;
        _serverVersion = string.IsNullOrWhiteSpace(serverVersion) ? "0.1.0" : serverVersion;
    }

    /// <summary>Handles one JSON line; returns null for notifications.</summary>
    public async Task<string?> HandleAsync(string line, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return ErrorResponse(null, -32700, "Parse error");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ErrorResponse(null, -32600, "Invalid Request");
            }

            JsonElement? id = root.TryGetProperty("id", out var idElement) ? idElement : null;
            if (!root.TryGetProperty("method", out var methodElement)
                || methodElement.ValueKind != JsonValueKind.String)
            {
                return id is null ? null : ErrorResponse(id, -32600, "Invalid Request");
            }

            var method = methodElement.GetString();
            var parameters = root.TryGetProperty("params", out var paramsElement)
                ? paramsElement
                : default;
            try
            {
                switch (method)
                {
                    case "initialize":
                        return ResultResponse(id, new
                        {
                            protocolVersion = ProtocolVersion,
                            capabilities = new { tools = new { } },
                            serverInfo = new { name = _serverName, version = _serverVersion },
                        });
                    case "notifications/initialized":
                    case "notifications/cancelled":
                        return null;
                    case "ping":
                        return ResultResponse(id, new { });
                    case "tools/list":
                        return ResultResponse(id, new
                        {
                            tools = _handler.Tools.Select(tool => new
                            {
                                name = tool.Name,
                                description = tool.Description,
                                inputSchema = JsonSerializer.Deserialize<JsonElement>(tool.InputSchemaJson),
                            }).ToArray(),
                        });
                    case "tools/call":
                        return await CallToolAsync(id, parameters, cancellationToken).ConfigureAwait(false);
                    default:
                        return id is null
                            ? null
                            : ErrorResponse(id, -32601, $"Method not found: {method}");
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                return id is null
                    ? null
                    : ErrorResponse(id, -32603, exception.Message);
            }
        }
    }

    private async Task<string?> CallToolAsync(
        JsonElement? id,
        JsonElement parameters,
        CancellationToken cancellationToken)
    {
        if (parameters.ValueKind != JsonValueKind.Object
            || !parameters.TryGetProperty("name", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            return ErrorResponse(id, -32602, "tools/call requires a tool name");
        }

        var name = nameElement.GetString()!;
        if (_handler.Tools.All(tool => tool.Name != name))
        {
            return ErrorResponse(id, -32602, $"Unknown tool: {name}");
        }

        var arguments = parameters.TryGetProperty("arguments", out var argumentsElement)
            ? argumentsElement
            : default;
        var result = await _handler.CallAsync(name, arguments, cancellationToken).ConfigureAwait(false);
        return ResultResponse(id, new
        {
            content = result.Content.Select(content => content.Type == "image"
                ? (object)new { type = "image", data = content.Data, mimeType = content.MimeType }
                : new { type = "text", text = content.Text }).ToArray(),
            isError = result.IsError,
        });
    }

    private static string ResultResponse(JsonElement? id, object result) =>
        Serialize(id, "result", result);

    private static string ErrorResponse(JsonElement? id, int code, string message) =>
        Serialize(id, "error", new { code, message });

    private static string Serialize(JsonElement? id, string member, object value)
    {
        var payload = new Dictionary<string, object?>
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            [member] = value,
        };
        return JsonSerializer.Serialize(payload);
    }
}
