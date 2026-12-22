using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.UiAutomation;

namespace OpenDive.Perception.Tests;

public sealed class UiTreeTextFormatterTests
{
    [Fact]
    public void Format_IncludesTreeMetadataAndFlags()
    {
        var tree = CreateTree();
        var text = UiTreeTextFormatter.Format(tree);

        Assert.Contains("Test Window", text);
        Assert.Contains("pid=42", text);
        Assert.Contains("elements=2", text);
        Assert.Contains("TRUNCATED", text);
        Assert.Contains("TIMEOUT", text);
        Assert.Contains("ERRORS", text);
    }

    [Fact]
    public void Format_NeverPrintsPasswordValues()
    {
        var text = UiTreeTextFormatter.Format(CreateTree());

        Assert.Contains("<password>", text);
        Assert.DoesNotContain("hunter2", text);
        Assert.Contains("hello world", text);
    }

    private static UiTreeSnapshot CreateTree()
    {
        var password = new UiElementSnapshot(
            "e0000",
            null,
            0,
            "Edit",
            "Password",
            "PasswordBox",
            new ScreenRect(10, 20, 100, 24),
            IsEnabled: true,
            IsOffscreen: false,
            IsPassword: true,
            Value: "hunter2",
            ["Value"],
            42,
            1234,
            "1.2");
        var text = new UiElementSnapshot(
            "e0001",
            "e0000",
            1,
            "Text",
            "Greeting",
            "GreetingText",
            new ScreenRect(10, 50, 120, 20),
            IsEnabled: false,
            IsOffscreen: false,
            IsPassword: false,
            Value: "hello\nworld",
            [],
            42,
            1234,
            "1.3");

        return new UiTreeSnapshot(
            DateTimeOffset.UtcNow,
            "Test Window",
            42,
            "TestProcess",
            0x1234,
            0x1234,
            [password, text],
            Truncated: true,
            TimedOut: true,
            HadErrors: true,
            Elapsed: TimeSpan.FromMilliseconds(123));
    }
}
