using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Tests;

internal static class TestData
{
    public static UiElementSnapshot Element(
        string id,
        string controlType = "Button",
        string? name = null,
        string? automationId = null,
        string? value = null,
        string? runtimeId = null,
        bool isPassword = false,
        ScreenRect? bounds = null,
        bool isEnabled = true) =>
        new(
            id,
            ParentId: null,
            Depth: 0,
            controlType,
            name,
            automationId,
            bounds ?? new ScreenRect(10, 10, 100, 24),
            isEnabled,
            IsOffscreen: false,
            isPassword,
            value,
            SupportedPatterns: ["Invoke", "Value"],
            ProcessId: 42,
            NativeWindowHandle: 0x100,
            runtimeId ?? id);

    public static UiTreeSnapshot Tree(params UiElementSnapshot[] elements) =>
        new(
            DateTimeOffset.UnixEpoch,
            "Testfenster",
            42,
            "test.exe",
            ForegroundWindowHandle: 0x100,
            RootWindowHandle: 0x100,
            elements,
            Truncated: false,
            TimedOut: false,
            HadErrors: false,
            TimeSpan.FromMilliseconds(4));

    public static MonitorObservation Monitor(string deviceName = "primary", byte[]? image = null) =>
        new(
            new MonitorLayout(
                deviceName,
                new ScreenRect(0, 0, 1920, 1080),
                new ScreenRect(0, 0, 1920, 1040),
                96,
                IsPrimary: true),
            new EncodedImage("image/png", 16, 16, image ?? [1, 2, 3, 4]),
            DirtyRects: []);

    public static ScreenObservation Observation(
        UiTreeSnapshot? ui = null,
        params MonitorObservation[] monitors) =>
        new(
            DateTimeOffset.UnixEpoch,
            ui ?? Tree(),
            monitors.Length == 0 ? [Monitor()] : monitors,
            new ScreenPoint(12, 34),
            IsDegraded: false,
            Warnings: []);

    public static ActionSequenceResult SequenceResult(
        ActionSequenceStatus status = ActionSequenceStatus.Completed,
        params ActionStepStatus[] steps)
    {
        var stepResults = (steps.Length == 0 ? [ActionStepStatus.Completed] : steps)
            .Select((step, index) => new ActionStepResult(
                $"s{index + 1}",
                step,
                "step",
                TimeSpan.FromMilliseconds(5)))
            .ToArray();
        return new ActionSequenceResult(
            "sequence",
            status,
            stepResults,
            NextStepIndex: stepResults.Length,
            CanResume: false,
            "sequence result");
    }
}
