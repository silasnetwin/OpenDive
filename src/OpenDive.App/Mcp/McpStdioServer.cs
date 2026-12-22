using System.IO;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Mcp;

namespace OpenDive.App.Mcp;

/// <summary>
/// Newline-delimited JSON-RPC over stdio. Nothing except protocol responses is
/// written to stdout; diagnostics go through the logger.
/// </summary>
public sealed class McpStdioServer
{
    private readonly McpProtocol _protocol;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly ILogger<McpStdioServer> _logger;

    public McpStdioServer(
        McpProtocol protocol,
        TextReader input,
        TextWriter output,
        ILogger<McpStdioServer> logger)
    {
        _protocol = protocol ?? throw new ArgumentNullException(nameof(protocol));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("MCP stdio server started.");
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await _input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string? response;
            try
            {
                response = await _protocol.HandleAsync(line, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "MCP request failed unexpectedly.");
                continue;
            }

            if (response is null)
            {
                continue;
            }

            await _output.WriteLineAsync(response).ConfigureAwait(false);
            await _output.FlushAsync().ConfigureAwait(false);
        }

        _logger.LogInformation("MCP stdio server stopped.");
    }
}
