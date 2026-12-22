using System.Globalization;
using System.IO;
using OpenDive.Core.Privacy;
using Serilog.Events;
using Serilog.Formatting;

namespace OpenDive.App.Logging;

/// <summary>
/// Wraps a Serilog formatter and redacts secret-looking values from the rendered line.
/// </summary>
internal sealed class RedactingTextFormatter : ITextFormatter
{
    private readonly ITextFormatter _inner;

    public RedactingTextFormatter(ITextFormatter inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public void Format(LogEvent logEvent, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        ArgumentNullException.ThrowIfNull(output);

        using var buffer = new StringWriter(CultureInfo.InvariantCulture);
        _inner.Format(logEvent, buffer);
        output.Write(SecretRedactor.Redact(buffer.ToString()));
    }
}
