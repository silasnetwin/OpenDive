using System.Text.RegularExpressions;

namespace OpenDive.Core.Privacy;

/// <summary>
/// Best-effort redaction for log lines and diagnostic text. It is a safety net,
/// not a substitute for never logging secrets in the first place.
/// </summary>
public static partial class SecretRedactor
{
    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var result = OpenAiStyleKey().Replace(value, "[REDACTED]");
        result = GoogleApiKey().Replace(result, "[REDACTED]");
        result = BearerToken().Replace(result, "Bearer [REDACTED]");
        result = NamedSecret().Replace(result, match =>
            $"{match.Groups[1].Value}{match.Groups[2].Value}[REDACTED]");
        return result;
    }

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_-]{16,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiStyleKey();

    [GeneratedRegex(@"\bAIza[0-9A-Za-z_-]{20,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleApiKey();

    [GeneratedRegex(@"\bBearer\s+[A-Za-z0-9._~+/=-]{16,}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerToken();

    [GeneratedRegex(
        @"\b(api[_-]?key|token|secret)\s*([=:])\s*[""']?([^""'\s,;]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedSecret();
}
