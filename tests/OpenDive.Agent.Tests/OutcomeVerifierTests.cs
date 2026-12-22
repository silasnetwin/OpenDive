using OpenDive.Agent.Verification;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Tests;

public sealed class OutcomeVerifierTests
{
    private readonly OutcomeVerifier _verifier = new();

    [Fact]
    public async Task UiTreeChanged_DetectsDifferentTrees()
    {
        var before = TestData.Observation(TestData.Tree(TestData.Element("e1", name: "Alt")));
        var after = TestData.Observation(TestData.Tree(TestData.Element("e1", name: "Neu")));

        var result = await _verifier.VerifyAsync(
            Spec(VerificationKind.UiTreeChanged), before, after, TestData.SequenceResult());

        Assert.True(result.Verified);
    }

    [Fact]
    public async Task UiTreeChanged_RejectsIdenticalTrees()
    {
        var observation = TestData.Observation();

        var result = await _verifier.VerifyAsync(
            Spec(VerificationKind.UiTreeChanged), observation, observation, TestData.SequenceResult());

        Assert.False(result.Verified);
    }

    [Fact]
    public async Task ForegroundWindowChanged_DetectsNewWindow()
    {
        var before = TestData.Observation(TestData.Tree());
        var tree = TestData.Tree() with { ForegroundWindowHandle = 0x200, WindowTitle = "Anderes Fenster" };
        var after = TestData.Observation(tree);

        var result = await _verifier.VerifyAsync(
            Spec(VerificationKind.ForegroundWindowChanged), before, after, TestData.SequenceResult());

        Assert.True(result.Verified);
    }

    [Fact]
    public async Task ElementValue_MatchesExpectedValue()
    {
        var element = TestData.Element("e1", "Edit", "Name", "NameBox", value: "Meier", runtimeId: "42.1");
        var after = TestData.Observation(TestData.Tree(element));
        var target = TrackedTarget.FromElement(element);

        var result = await _verifier.VerifyAsync(
            Spec(VerificationKind.ElementValue, target: target, expectedValue: "Meier"),
            TestData.Observation(),
            after,
            TestData.SequenceResult());

        Assert.True(result.Verified);
    }

    [Fact]
    public async Task ElementValue_RejectsMismatchAndPassword()
    {
        var element = TestData.Element("e1", "Edit", "Name", "NameBox", value: "Meier", runtimeId: "42.1");
        var password = TestData.Element(
            "e2", "Edit", "Passwort", "PasswordBox", value: "geheim", runtimeId: "42.2", isPassword: true);
        var after = TestData.Observation(TestData.Tree(element, password));

        var mismatch = await _verifier.VerifyAsync(
            Spec(VerificationKind.ElementValue, target: TrackedTarget.FromElement(element), expectedValue: "Anders"),
            TestData.Observation(),
            after,
            TestData.SequenceResult());
        var secret = await _verifier.VerifyAsync(
            Spec(VerificationKind.ElementValue, target: TrackedTarget.FromElement(password), expectedValue: "geheim"),
            TestData.Observation(),
            after,
            TestData.SequenceResult());

        Assert.False(mismatch.Verified);
        Assert.False(secret.Verified);
    }

    [Fact]
    public async Task TextAppears_RequiresNewlyAppearedText()
    {
        var before = TestData.Observation(TestData.Tree(TestData.Element("e1", name: "Alt")));
        var after = TestData.Observation(TestData.Tree(TestData.Element("e1", name: "Gespeichert")));

        var newly = await _verifier.VerifyAsync(
            Spec(VerificationKind.TextAppears, expectedText: "Gespeichert"),
            before,
            after,
            TestData.SequenceResult());
        var already = await _verifier.VerifyAsync(
            Spec(VerificationKind.TextAppears, expectedText: "Alt"),
            before,
            after,
            TestData.SequenceResult());

        Assert.True(newly.Verified);
        Assert.False(already.Verified);
    }

    [Fact]
    public async Task VisualChanged_ComparesMonitorImages()
    {
        var before = TestData.Observation(monitors: [TestData.Monitor(image: [1, 2, 3])]);
        var changed = TestData.Observation(monitors: [TestData.Monitor(image: [4, 5, 6])]);
        var same = TestData.Observation(monitors: [TestData.Monitor(image: [1, 2, 3])]);

        var changedResult = await _verifier.VerifyAsync(
            Spec(VerificationKind.VisualChanged), before, changed, TestData.SequenceResult());
        var sameResult = await _verifier.VerifyAsync(
            Spec(VerificationKind.VisualChanged), before, same, TestData.SequenceResult());

        Assert.True(changedResult.Verified);
        Assert.False(sameResult.Verified);
    }

    [Fact]
    public async Task ActionSequenceChanged_RequiresCompletedStep()
    {
        var observation = TestData.Observation();

        var completed = await _verifier.VerifyAsync(
            Spec(VerificationKind.ActionSequenceChanged),
            observation,
            observation,
            TestData.SequenceResult(ActionSequenceStatus.Completed, ActionStepStatus.Completed));
        var failed = await _verifier.VerifyAsync(
            Spec(VerificationKind.ActionSequenceChanged),
            observation,
            observation,
            TestData.SequenceResult(ActionSequenceStatus.Failed, ActionStepStatus.Failed));

        Assert.True(completed.Verified);
        Assert.False(failed.Verified);
    }

    [Fact]
    public async Task NoVerificationKind_IsNeverVerified()
    {
        var observation = TestData.Observation();

        var result = await _verifier.VerifyAsync(
            Spec(VerificationKind.None), observation, observation, TestData.SequenceResult());

        Assert.False(result.Verified);
    }

    private static AgentVerificationSpec Spec(
        VerificationKind kind,
        OpenDive.Core.Automation.TrackedTarget? target = null,
        string? expectedValue = null,
        string? expectedText = null) =>
        new(kind, target, expectedValue, expectedText, TimeSpan.FromMilliseconds(250));
}
