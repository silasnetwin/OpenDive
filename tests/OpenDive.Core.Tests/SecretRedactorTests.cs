using OpenDive.Core.Privacy;

namespace OpenDive.Core.Tests;

public sealed class SecretRedactorTests
{
    [Theory]
    [InlineData("key=sk-abcdefghijklmnopqrstuvwxyz", "key=[REDACTED]")]
    [InlineData("google AIza1234567890abcdefghijklmnop", "google [REDACTED]")]
    [InlineData("Authorization: Bearer abcdefghijklmnopqrstuvwxyz", "Authorization: Bearer [REDACTED]")]
    [InlineData("token=supersecretvalue", "token=[REDACTED]")]
    public void Redact_MasksSecretValues(string input, string expected)
    {
        Assert.Equal(expected, SecretRedactor.Redact(input));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("OpenDive is ready.", "OpenDive is ready.")]
    public void Redact_LeavesOrdinaryTextAlone(string? input, string expected)
    {
        Assert.Equal(expected, SecretRedactor.Redact(input));
    }
}
