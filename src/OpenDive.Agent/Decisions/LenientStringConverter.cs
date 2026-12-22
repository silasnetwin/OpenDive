using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenDive.Agent.Decisions;

/// <summary>
/// Vision models frequently emit numbers, booleans or nested values where the
/// schema asks for a string. Coercing primitives (and keeping structured values as
/// raw JSON text) keeps a single sloppy field from failing the whole decision.
/// </summary>
public sealed class LenientStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => Encoding.UTF8.GetString(reader.ValueSpan),
            JsonTokenType.True => "true",
            JsonTokenType.False => "false",
            JsonTokenType.Null => null,
            JsonTokenType.StartObject or JsonTokenType.StartArray => RawText(ref reader),
            _ => null,
        };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);

    private static string RawText(ref Utf8JsonReader reader)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.GetRawText();
    }
}
