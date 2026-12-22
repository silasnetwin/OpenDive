using System.Reflection;

namespace OpenDive.Voice.Tests;

public sealed class ModuleScaffoldTests
{
    [Fact]
    public void ModuleAssembly_IsReferenced()
    {
        var assembly = Assembly.Load("OpenDive.Voice");

        Assert.Equal("OpenDive.Voice", assembly.GetName().Name);
    }
}
