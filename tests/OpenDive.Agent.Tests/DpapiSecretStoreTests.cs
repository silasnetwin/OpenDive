using OpenDive.Agent.Secrets;

namespace OpenDive.Agent.Tests;

public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"OpenDive-secrets-tests-{Guid.NewGuid():N}");

    public DpapiSecretStoreTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public async Task SetGetDelete_RoundtripsAcrossInstances()
    {
        var file = Path.Combine(_directory, "secrets.dat");
        using (var store = new DpapiSecretStore(file))
        {
            await store.SetAsync("provider.openai.apiKey", "sk-test-value");
        }

        using (var reopened = new DpapiSecretStore(file))
        {
            Assert.Equal("sk-test-value", await reopened.GetAsync("provider.openai.apiKey"));
            await reopened.DeleteAsync("provider.openai.apiKey");
            Assert.Null(await reopened.GetAsync("provider.openai.apiKey"));
        }
    }

    [Fact]
    public async Task Set_NeverWritesPlaintextToDisk()
    {
        var file = Path.Combine(_directory, "secrets.dat");
        using var store = new DpapiSecretStore(file);

        await store.SetAsync("token", "super-geheimer-wert");

        var raw = await File.ReadAllTextAsync(file);
        Assert.DoesNotContain("super-geheimer-wert", raw, StringComparison.Ordinal);
        Assert.Equal("super-geheimer-wert", await store.GetAsync("token"));
    }

    [Fact]
    public async Task Get_Missing_ReturnsNull()
    {
        using var store = new DpapiSecretStore(Path.Combine(_directory, "secrets.dat"));

        Assert.Null(await store.GetAsync("missing"));
    }

    [Fact]
    public async Task Set_EmptyValue_Throws()
    {
        using var store = new DpapiSecretStore(Path.Combine(_directory, "secrets.dat"));

        await Assert.ThrowsAsync<ArgumentException>(() => store.SetAsync("name", "   "));
    }

    [Fact]
    public async Task Names_WithControlCharacters_AreRejected()
    {
        using var store = new DpapiSecretStore(Path.Combine(_directory, "secrets.dat"));

        await Assert.ThrowsAsync<ArgumentException>(() => store.GetAsync("bad\nname"));
    }

    [Fact]
    public async Task CorruptedFile_ThrowsInvalidOperation()
    {
        var file = Path.Combine(_directory, "secrets.dat");
        await File.WriteAllTextAsync(file, "{ this is not json");
        using var store = new DpapiSecretStore(file);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetAsync("token"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
