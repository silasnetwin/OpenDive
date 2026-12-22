using System.Reflection;

namespace OpenDive.Overlay.Tests;

public sealed class ModuleScaffoldTests
{
    [Fact]
    public void ModuleAssembly_IsReferenced()
    {
        var assembly = Assembly.Load("OpenDive.Overlay");

        Assert.Equal("OpenDive.Overlay", assembly.GetName().Name);
    }
}
