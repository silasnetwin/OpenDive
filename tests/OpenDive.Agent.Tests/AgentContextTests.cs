using OpenDive.Core.Agent;

namespace OpenDive.Agent.Tests;

public sealed class AgentContextTests
{
    [Fact]
    public void ApplyUserInstruction_KeepsOriginalGoalAndUpdatesActiveGoal()
    {
        var context = new AgentContext("Öffne die Rechnung");

        context.ApplyUserInstruction("Nimm die zweite Datei", AgentMessageSource.Text);

        Assert.Equal("Öffne die Rechnung", context.OriginalGoal);
        Assert.Equal("Nimm die zweite Datei", context.ActiveGoal);
        Assert.Single(context.Instructions);
        Assert.Single(context.Messages);
    }

    [Fact]
    public void ApplyUserInstruction_Empty_IsIgnored()
    {
        var context = new AgentContext("Ziel");

        context.ApplyUserInstruction("   ", AgentMessageSource.Voice);

        Assert.Equal("Ziel", context.ActiveGoal);
        Assert.Empty(context.Instructions);
    }

    [Fact]
    public void Remember_IsCaseInsensitiveAndOverwrites()
    {
        var context = new AgentContext("Ziel");

        context.Remember(new Dictionary<string, string> { ["Datei"] = "a.txt" });
        context.Remember(new Dictionary<string, string> { ["datei"] = "b.txt" });

        Assert.Single(context.Memory);
        Assert.Equal("b.txt", context.Memory["DATEI"]);
    }

    [Fact]
    public void Remember_TrimsKeysAndDropsBlankKeys()
    {
        var context = new AgentContext("Ziel");

        context.Remember(new Dictionary<string, string>
        {
            [" kunde "] = "Meier",
            ["   "] = "ignored",
        });

        Assert.Equal("Meier", context.Memory["kunde"]);
        Assert.Single(context.Memory);
    }

    [Fact]
    public void RecentSteps_ReturnsOnlyTheTail()
    {
        var context = new AgentContext("Ziel");
        for (var index = 1; index <= 10; index++)
        {
            context.AddStep(new AgentStepRecord(
                index,
                $"Schritt {index}",
                [],
                OpenDive.Core.Automation.ActionSequenceStatus.Completed,
                "ok",
                DateTimeOffset.UnixEpoch));
        }

        var recent = context.RecentSteps(3);

        Assert.Equal([8, 9, 10], recent.Select(step => step.Index));
    }

    [Fact]
    public void DescribeInstructions_NumbersAllInstructions()
    {
        var context = new AgentContext("Ziel");
        context.ApplyUserInstruction("Erste", AgentMessageSource.Text);
        context.ApplyUserInstruction("Zweite", AgentMessageSource.Voice);

        var description = context.DescribeInstructions();

        Assert.Contains("1. Erste", description, StringComparison.Ordinal);
        Assert.Contains("2. Zweite", description, StringComparison.Ordinal);
    }
}
