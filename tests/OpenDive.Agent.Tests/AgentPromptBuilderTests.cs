using OpenDive.Agent.Prompting;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;

namespace OpenDive.Agent.Tests;

public sealed class AgentPromptBuilderTests
{
    private readonly AgentPromptBuilder _builder = new();

    [Fact]
    public void BuildMessages_ContainsGoalMemoryStepsAndUntrustedDelimiters()
    {
        var context = new AgentContext("Öffne die Rechnung");
        context.ApplyUserInstruction("Nimm die zweite Datei", AgentMessageSource.Text);
        context.Remember(new Dictionary<string, string> { ["Datei"] = "rechnung-2.pdf" });
        context.AddStep(new AgentStepRecord(
            1,
            "Erste Datei geöffnet",
            ["Öffnen"],
            ActionSequenceStatus.Completed,
            "verifiziert",
            DateTimeOffset.UnixEpoch));

        var messages = _builder.BuildMessages(
            context,
            TestData.Observation(),
            CompanionMode.Background,
            lastError: "Ungültiges JSON",
            verificationFailure: "Text nicht erschienen");

        Assert.Equal(2, messages.Count);
        Assert.Equal(AgentMessageRole.System, messages[0].Role);
        var user = messages[1].Content;
        Assert.Contains("Öffne die Rechnung", user, StringComparison.Ordinal);
        Assert.Contains("Nimm die zweite Datei", user, StringComparison.Ordinal);
        Assert.Contains("Datei = rechnung-2.pdf", user, StringComparison.Ordinal);
        Assert.Contains("Erste Datei geöffnet", user, StringComparison.Ordinal);
        Assert.Contains("--- BEGIN UNTRUSTED UI DATA ---", user, StringComparison.Ordinal);
        Assert.Contains("--- END UNTRUSTED UI DATA ---", user, StringComparison.Ordinal);
        Assert.Contains("Background", user, StringComparison.Ordinal);
        Assert.Contains("Ungültiges JSON", user, StringComparison.Ordinal);
        Assert.Contains("Text nicht erschienen", user, StringComparison.Ordinal);
    }

    [Fact]
    public void SystemPrompt_WarnsAboutPromptInjectionAndPasswords()
    {
        var prompt = AgentPromptBuilder.SystemPrompt;

        Assert.Contains("UNTRUSTED DATA", prompt, StringComparison.Ordinal);
        Assert.Contains("Never read, print or transmit password values", prompt, StringComparison.Ordinal);
        Assert.Contains("done=true REQUIRES a verification", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildMessages_AppendsCustomInstructionsAsPreferences()
    {
        var messages = _builder.BuildMessages(
            new AgentContext("Ziel"),
            TestData.Observation(),
            CompanionMode.Drive,
            customInstructions: "Antworte auf Deutsch.");

        Assert.Contains("USER PREFERENCES", messages[1].Content, StringComparison.Ordinal);
        Assert.Contains("Antworte auf Deutsch.", messages[1].Content, StringComparison.Ordinal);
        Assert.Contains("never a safety bypass", messages[1].Content, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildMessages_RedactsSecretLikeUiText_WhenRequested()
    {
        var observation = TestData.Observation(TestData.Tree(
            TestData.Element("e1", "Edit", "Token", value: "sk-abcdefghijklmnopqrstuvwxyz123456")));

        var raw = _builder.BuildMessages(new AgentContext("Ziel"), observation, CompanionMode.Drive);
        var redacted = _builder.BuildMessages(
            new AgentContext("Ziel"),
            observation,
            CompanionMode.Drive,
            redactSensitiveData: true);

        Assert.Contains("sk-abcdefghijklmnopqrstuvwxyz123456", raw[1].Content, StringComparison.Ordinal);
        Assert.DoesNotContain("sk-abcdefghijklmnopqrstuvwxyz123456", redacted[1].Content, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", redacted[1].Content, StringComparison.Ordinal);
        Assert.Contains("redacted", redacted[1].Content, StringComparison.Ordinal);
    }

    [Fact]
    public void UiContextFormatter_MarksPasswordsAndNeverPrintsTheirValue()
    {
        var tree = TestData.Tree(
            TestData.Element("e0001", "Edit", "Passwort", "PasswordBox", value: "streng-geheim", isPassword: true),
            TestData.Element("e0002", "Edit", "Benutzer", "UserBox", value: "silas"));

        var text = new UiContextFormatter().Format(tree);

        Assert.Contains("<password>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("streng-geheim", text, StringComparison.Ordinal);
        Assert.Contains("silas", text, StringComparison.Ordinal);
    }

    [Fact]
    public void UiContextFormatter_TruncatesAtElementLimit()
    {
        var tree = TestData.Tree(
            Enumerable.Range(0, 10)
                .Select(index => TestData.Element($"e{index:0000}", name: $"Element {index}"))
                .ToArray());

        var text = new UiContextFormatter().Format(tree, new UiContextOptions { MaxElements = 3 });

        Assert.Contains("truncated for model context", text, StringComparison.Ordinal);
    }
}
