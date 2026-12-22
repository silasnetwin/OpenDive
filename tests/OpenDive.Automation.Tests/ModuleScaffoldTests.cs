using System.Reflection;

namespace OpenDive.Automation.Tests;

public sealed class ModuleScaffoldTests
{
    [Fact]
    public void ModuleAssembly_IsReferenced()
    {
        var assembly = Assembly.Load("OpenDive.Automation");

        Assert.Equal("OpenDive.Automation", assembly.GetName().Name);
    }
}
