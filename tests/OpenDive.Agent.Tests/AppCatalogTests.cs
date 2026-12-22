using OpenDive.Agent.FastPath;

namespace OpenDive.Agent.Tests;

public sealed class AppCatalogTests
{
    [Theory]
    [InlineData("firefox")]
    [InlineData("Firefox")]
    [InlineData("mozilla")]
    public void Resolve_KnownAlias_FindsSingleApp(string query)
    {
        var result = new AppCatalog().Resolve(query);

        Assert.False(result.IsAmbiguous);
        Assert.Equal("firefox", result.Best?.Id);
    }

    [Fact]
    public void Resolve_Typo_UsesEditDistance()
    {
        var result = new AppCatalog().Resolve("firefx");

        Assert.False(result.IsAmbiguous);
        Assert.Equal("firefox", result.Best?.Id);
    }

    [Fact]
    public void Resolve_TwoEquallyGoodEntries_IsAmbiguous()
    {
        var catalog = new AppCatalog(
        [
            new AppEntry("alpha-tool", "Alpha Tool", ["alpha tool"], "alpha.exe"),
            new AppEntry("alpha-app", "Alpha App", ["alpha app"], "alpha-app.exe"),
        ]);

        var result = catalog.Resolve("alpha");

        Assert.True(result.IsAmbiguous);
        Assert.Null(result.Best);
        Assert.Equal(2, result.Matches.Count);
    }

    [Fact]
    public void Resolve_Unknown_ReturnsNoMatch()
    {
        var result = new AppCatalog().Resolve("unbekannte-anwendung");

        Assert.Empty(result.Matches);
        Assert.False(result.IsAmbiguous);
    }

    [Fact]
    public void Resolve_Empty_ReturnsNoMatch()
    {
        Assert.Empty(new AppCatalog().Resolve("   ").Matches);
    }
}
