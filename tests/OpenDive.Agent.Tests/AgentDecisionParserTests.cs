using OpenDive.Agent.Decisions;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;

namespace OpenDive.Agent.Tests;

public sealed class AgentDecisionParserTests
{
    private readonly AgentDecisionParser _parser = new();
    private readonly OpenDive.Core.Perception.UiTreeSnapshot _tree = TestData.Tree(
        TestData.Element("e0001", "Edit", "Name", "NameBox"),
        TestData.Element("e0002", "Button", "Speichern", "SaveButton"));

    [Fact]
    public void Parse_ValidActionBatch_ResolvesTargets()
    {
        const string json = """
            {
              "summary": "Name eingeben und speichern",
              "actions": [
                { "kind": "focus", "targetId": "e0001", "description": "Feld fokussieren" },
                { "kind": "type", "text": "Meier" },
                { "kind": "invoke", "targetId": "e0002" }
              ],
              "done": false,
              "memory": { "Kunde": "Meier" },
              "verification": { "kind": "TextAppears", "expectedText": "Meier", "timeoutMs": 1500 }
            }
            """;

        var decision = _parser.Parse(json, _tree);

        Assert.Equal(3, decision.Actions.Count);
        Assert.Equal(AutomationActionKind.FocusElement, decision.Actions[0].Action.Kind);
        Assert.Equal("NameBox", decision.Actions[0].Action.Target?.AutomationId);
        Assert.Equal("Meier", decision.Actions[1].Action.Text);
        Assert.Equal(VerificationKind.TextAppears, decision.Verification?.Kind);
        Assert.Equal(TimeSpan.FromMilliseconds(1500), decision.Verification?.Timeout);
        Assert.Equal("Meier", decision.Memory["kunde"]);
    }

    [Fact]
    public void Parse_FencedJson_IsAccepted()
    {
        const string text = """
            Hier ist der Plan:
            ```json
            { "summary": "Antwort", "done": true, "finalAnswer": "Fertig." }
            ```
            """;

        var decision = _parser.Parse(text, _tree);

        Assert.True(decision.Done);
        Assert.Equal("Fertig.", decision.FinalAnswer);
    }

    [Fact]
    public void Parse_UnknownTargetId_Throws()
    {
        const string json = """
            { "summary": "Klick", "actions": [ { "kind": "click", "targetId": "e9999" } ] }
            """;

        var exception = Assert.Throws<AgentDecisionException>(() => _parser.Parse(json, _tree));
        Assert.Contains("e9999", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_UnknownActionKind_Throws()
    {
        const string json = """
            { "summary": "X", "actions": [ { "kind": "teleport", "targetId": "e0001" } ] }
            """;

        Assert.Throws<AgentDecisionException>(() => _parser.Parse(json, _tree));
    }

    [Fact]
    public void Parse_TypeTextWithoutText_Throws()
    {
        const string json = """
            { "summary": "X", "actions": [ { "kind": "type" } ] }
            """;

        Assert.Throws<AgentDecisionException>(() => _parser.Parse(json, _tree));
    }

    [Fact]
    public void Parse_DoneAfterActionsWithoutVerification_Throws()
    {
        const string json = """
            {
              "summary": "Speichern",
              "actions": [ { "kind": "invoke", "targetId": "e0002" } ],
              "done": true
            }
            """;

        Assert.Throws<AgentDecisionException>(() => _parser.Parse(json, _tree));
    }

    [Fact]
    public void Parse_EmptyWithoutActionsQuestionOrDone_Throws()
    {
        const string json = """{ "summary": "Nichts" }""";

        Assert.Throws<AgentDecisionException>(() => _parser.Parse(json, _tree));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("kein JSON")]
    public void Parse_EmptyOrInvalid_Throws(string text)
    {
        Assert.Throws<AgentDecisionException>(() => _parser.Parse(text, _tree));
    }

    [Fact]
    public void Parse_PointOnlyClick_IsAllowed()
    {
        const string json = """
            { "summary": "Klick", "actions": [ { "kind": "click", "point": { "x": 100, "y": 200 } } ] }
            """;

        var decision = _parser.Parse(json, _tree);

        Assert.Equal(new OpenDive.Core.Display.ScreenPoint(100, 200), decision.Actions[0].Action.Point);
        Assert.Null(decision.Actions[0].Action.Target);
    }
}
