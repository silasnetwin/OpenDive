using System.Reflection;

namespace OpenDive.Perception.Tests;

public sealed class ModuleScaffoldTests
{
    [Fact]
    public void ModuleAssembly_IsReferenced()
    {
        var assembly = Assembly.Load("OpenDive.Perception");

        Assert.Equal("OpenDive.Perception", assembly.GetName().Name);
    }
}
