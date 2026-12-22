using System.Reflection;

namespace OpenDive.Agent.Tests;

public sealed class ModuleScaffoldTests
{
    [Fact]
    public void ModuleAssembly_IsReferenced()
    {
        var assembly = Assembly.Load("OpenDive.Agent");

        Assert.Equal("OpenDive.Agent", assembly.GetName().Name);
    }
}
