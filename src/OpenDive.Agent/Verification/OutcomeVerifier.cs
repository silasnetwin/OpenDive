using System.Security.Cryptography;
using System.Text;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Verification;

/// <summary>
/// Deterministic post-action checks. The agent loop polls this verifier until the
/// specification's deadline, so a model cannot mark a task done on a guess.
/// </summary>
public sealed class OutcomeVerifier : IOutcomeVerifier
{
    public Task<AgentVerification> VerifyAsync(
        AgentVerificationSpec specification,
        ScreenObservation before,
        ScreenObservation after,
        ActionSequenceResult sequenceResult,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(sequenceResult);
        cancellationToken.ThrowIfCancellationRequested();

        var result = specification.Kind switch
        {
            VerificationKind.UiTreeChanged => VerifyUiTreeChanged(before, after),
            VerificationKind.ForegroundWindowChanged => VerifyForegroundChanged(before, after),
            VerificationKind.ElementValue => VerifyElementValue(specification, after),
            VerificationKind.TextAppears => VerifyTextAppears(specification, before, after),
            VerificationKind.VisualChanged => VerifyVisualChanged(before, after),
            VerificationKind.ActionSequenceChanged => VerifySequenceChanged(sequenceResult),
            _ => new AgentVerification(
                specification.Kind,
                Verified: false,
                "No verifiable outcome was specified.",
                Expected: null,
                Actual: null),
        };
        return Task.FromResult(result);
    }

    private static AgentVerification VerifyUiTreeChanged(
        ScreenObservation before,
        ScreenObservation after)
    {
        var previous = UiFingerprint(before.Ui);
        var current = UiFingerprint(after.Ui);
        return new AgentVerification(
            VerificationKind.UiTreeChanged,
            previous != current,
            previous != current
                ? "The UI Automation tree changed."
                : "The UI Automation tree is unchanged.",
            "changed UIA tree",
            current);
    }

    private static AgentVerification VerifyForegroundChanged(
        ScreenObservation before,
        ScreenObservation after)
    {
        var changed = before.Ui.ForegroundWindowHandle != after.Ui.ForegroundWindowHandle
            || before.Ui.ProcessId != after.Ui.ProcessId
            || !string.Equals(before.Ui.WindowTitle, after.Ui.WindowTitle, StringComparison.Ordinal);
        return new AgentVerification(
            VerificationKind.ForegroundWindowChanged,
            changed,
            changed ? "The foreground window changed." : "The foreground window is unchanged.",
            "different foreground window",
            $"0x{after.Ui.ForegroundWindowHandle:X} {after.Ui.WindowTitle}");
    }

    private static AgentVerification VerifyElementValue(
        AgentVerificationSpec specification,
        ScreenObservation after)
    {
        if (specification.Target is null)
        {
            return new AgentVerification(
                VerificationKind.ElementValue,
                Verified: false,
                "ElementValue requires a target.",
                specification.ExpectedValue,
                null);
        }

        var element = FindElement(after.Ui, specification.Target);
        if (element is null)
        {
            return new AgentVerification(
                VerificationKind.ElementValue,
                Verified: false,
                "The target element is not present after the action.",
                specification.ExpectedValue,
                null);
        }

        var actual = element.IsPassword ? "<password>" : element.Value;
        var verified = !element.IsPassword
            && string.Equals(actual, specification.ExpectedValue, StringComparison.Ordinal);
        return new AgentVerification(
            VerificationKind.ElementValue,
            verified,
            verified
                ? "The target value matches."
                : "The target value does not match.",
            specification.ExpectedValue,
            actual);
    }

    private static AgentVerification VerifyTextAppears(
        AgentVerificationSpec specification,
        ScreenObservation before,
        ScreenObservation after)
    {
        if (string.IsNullOrWhiteSpace(specification.ExpectedText))
        {
            return new AgentVerification(
                VerificationKind.TextAppears,
                Verified: false,
                "TextAppears requires expected text.",
                null,
                null);
        }

        var expected = specification.ExpectedText;
        var previousCount = CountText(before.Ui, expected);
        var currentCount = CountText(after.Ui, expected);
        var verified = currentCount > previousCount;
        return new AgentVerification(
            VerificationKind.TextAppears,
            verified,
            verified
                ? "The expected text appeared."
                : "The expected text did not newly appear.",
            expected,
            $"{previousCount} -> {currentCount}");
    }

    private static AgentVerification VerifyVisualChanged(
        ScreenObservation before,
        ScreenObservation after)
    {
        var previous = before.Monitors.ToDictionary(
            monitor => monitor.Monitor.DeviceName,
            monitor => Hash(monitor.Image.Data),
            StringComparer.OrdinalIgnoreCase);
        var changed = after.Monitors
            .Where(monitor => previous.TryGetValue(monitor.Monitor.DeviceName, out var oldHash)
                && !string.Equals(oldHash, Hash(monitor.Image.Data), StringComparison.Ordinal))
            .Select(monitor => monitor.Monitor.DeviceName)
            .ToArray();
        return new AgentVerification(
            VerificationKind.VisualChanged,
            changed.Length > 0,
            changed.Length > 0
                ? "At least one monitor image changed."
                : "No monitor image changed.",
            "visual difference",
            changed.Length > 0 ? string.Join(", ", changed) : "none");
    }

    private static AgentVerification VerifySequenceChanged(ActionSequenceResult sequenceResult)
    {
        var completed = sequenceResult.Steps.Count(step => step.Status == ActionStepStatus.Completed);
        var verified = completed > 0
            && sequenceResult.Status is not ActionSequenceStatus.Failed
                and not ActionSequenceStatus.Denied
                and not ActionSequenceStatus.Stopped;
        return new AgentVerification(
            VerificationKind.ActionSequenceChanged,
            verified,
            verified
                ? "The action sequence completed at least one step."
                : "The action sequence did not complete a step.",
            "completed action sequence",
            $"{sequenceResult.Status}, {completed} completed");
    }

    private static UiElementSnapshot? FindElement(UiTreeSnapshot tree, TrackedTarget target)
    {
        if (!string.IsNullOrEmpty(target.RuntimeId))
        {
            var byRuntime = tree.Elements.FirstOrDefault(
                element => string.Equals(element.RuntimeId, target.RuntimeId, StringComparison.Ordinal));
            if (byRuntime is not null)
            {
                return byRuntime;
            }
        }

        return tree.Elements.FirstOrDefault(element =>
            (!string.IsNullOrEmpty(target.AutomationId)
                && string.Equals(element.AutomationId, target.AutomationId, StringComparison.Ordinal))
            || (!string.IsNullOrEmpty(target.Name)
                && string.Equals(element.Name, target.Name, StringComparison.Ordinal)
                && string.Equals(element.ControlType, target.ControlType, StringComparison.Ordinal)));
    }

    private static int CountText(UiTreeSnapshot tree, string expected) =>
        tree.Elements.Count(element =>
            (element.Name?.Contains(expected, StringComparison.OrdinalIgnoreCase) ?? false)
            || (!element.IsPassword
                && (element.Value?.Contains(expected, StringComparison.OrdinalIgnoreCase) ?? false)));

    public static string UiFingerprint(UiTreeSnapshot tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var builder = new StringBuilder();
        builder.Append(tree.ForegroundWindowHandle).Append('|').Append(tree.ProcessId).Append('|');
        foreach (var element in tree.Elements)
        {
            builder.Append(element.RuntimeId).Append('|')
                .Append(element.ControlType).Append('|')
                .Append(element.Name).Append('|')
                .Append(element.AutomationId).Append('|')
                .Append(element.Bounds.X).Append(',')
                .Append(element.Bounds.Y).Append(',')
                .Append(element.Bounds.Width).Append(',')
                .Append(element.Bounds.Height).Append('|')
                .Append(element.IsEnabled).Append('|')
                .Append(element.IsPassword).Append('|')
                .Append(element.IsPassword ? null : element.Value).Append(';');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
}
