using System.Text.Json;
using OpenDive.Core.Mcp;

namespace OpenDive.Core.Tests;

public sealed class McpProtocolTests
{
    private readonly FakeToolHandler _handler = new();

    [Fact]
    public async Task Initialize_ReportsCapabilitiesAndServerInfo()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");

        using var document = JsonDocument.Parse(response!);
        var result = document.RootElement.GetProperty("result");
        Assert.Equal(McpProtocol.ProtocolVersion, result.GetProperty("protocolVersion").GetString());
        Assert.True(result.GetProperty("capabilities").TryGetProperty("tools", out _));
        Assert.Equal("opendive", result.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.Equal(1, document.RootElement.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task ToolsList_ReturnsSchema()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":"abc","method":"tools/list"}""");

        using var document = JsonDocument.Parse(response!);
        var tools = document.RootElement.GetProperty("result").GetProperty("tools");
        Assert.Equal(3, tools.GetArrayLength());
        Assert.Equal("echo", tools[0].GetProperty("name").GetString());
        Assert.Equal("object", tools[0].GetProperty("inputSchema").GetProperty("type").GetString());
        Assert.Equal("abc", document.RootElement.GetProperty("id").GetString());
    }

    [Fact]
    public async Task ToolsCall_InvokesHandlerAndWrapsText()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"echo","arguments":{"text":"hallo"}}}""");

        using var document = JsonDocument.Parse(response!);
        var result = document.RootElement.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());
        var content = result.GetProperty("content");
        Assert.Equal("text", content[0].GetProperty("type").GetString());
        Assert.Equal("echo:hallo", content[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task ToolsCall_Image_ContainsMimeTypeAndBase64()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"image","arguments":{}}}""");

        using var document = JsonDocument.Parse(response!);
        var content = document.RootElement.GetProperty("result").GetProperty("content");
        Assert.Equal("caption", content[0].GetProperty("text").GetString());
        Assert.Equal("image/png", content[1].GetProperty("mimeType").GetString());
        Assert.Equal(Convert.ToBase64String([1, 2, 3]), content[1].GetProperty("data").GetString());
    }

    [Fact]
    public async Task ToolsCall_UnknownTool_ReturnsInvalidParams()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"missing","arguments":{}}}""");

        using var document = JsonDocument.Parse(response!);
        Assert.Equal(-32602, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task Notification_ProducesNoResponse()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""");

        Assert.Null(response);
    }

    [Fact]
    public async Task UnknownMethod_ReturnsMethodNotFound()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":5,"method":"resources/list"}""");

        using var document = JsonDocument.Parse(response!);
        Assert.Equal(-32601, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task InvalidJson_ReturnsParseError()
    {
        var response = await Protocol().HandleAsync("{ not json");

        using var document = JsonDocument.Parse(response!);
        Assert.Equal(-32700, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("id").ValueKind);
    }

    [Fact]
    public async Task HandlerException_ReturnsInternalError()
    {
        var response = await Protocol().HandleAsync(
            """{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"explode","arguments":{}}}""");

        using var document = JsonDocument.Parse(response!);
        Assert.Equal(-32603, document.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task Ping_ReturnsEmptyResult()
    {
        var response = await Protocol().HandleAsync("""{"jsonrpc":"2.0","id":7,"method":"ping"}""");

        using var document = JsonDocument.Parse(response!);
        Assert.Equal(JsonValueKind.Object, document.RootElement.GetProperty("result").ValueKind);
    }

    private McpProtocol Protocol() => new(_handler, "opendive", "1.2.3");

    private sealed class FakeToolHandler : IMcpToolHandler
    {
        public IReadOnlyList<McpToolDefinition> Tools { get; } =
        [
            new("echo", "Echoes text", """{"type":"object","properties":{"text":{"type":"string"}}}"""),
            new("image", "Returns an image", """{"type":"object"}"""),
            new("explode", "Throws", """{"type":"object"}"""),
        ];

        public Task<McpToolResult> CallAsync(
            string name,
            JsonElement arguments,
            CancellationToken cancellationToken = default) =>
            name switch
            {
                "echo" => Task.FromResult(McpToolResult.Text(
                    "echo:" + (arguments.TryGetProperty("text", out var text) ? text.GetString() : string.Empty))),
                "image" => Task.FromResult(McpToolResult.Image("image/png", [1, 2, 3], "caption")),
                _ => throw new InvalidOperationException("boom"),
            };
    }
}
