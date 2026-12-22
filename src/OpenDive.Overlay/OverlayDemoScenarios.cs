using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Overlay;

/// <summary>
/// Deterministic sample sequence for the overlay demo and snapshot output.
/// </summary>
public static class OverlayDemoScenarios
{
    public static ActionSequence CreateSequence(MonitorLayout monitor, CompanionMode mode = CompanionMode.DryRun)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        var scale = monitor.Dpi / 96.0;
        var work = monitor.WorkArea;

        var email = Target(
            "demo.email",
            "EmailBox",
            "E-Mail",
            new ScreenRect(
                work.X + (int)(work.Width * 0.16),
                work.Y + (int)(work.Height * 0.30),
                (int)(360 * scale),
                (int)(48 * scale)));
        var password = Target(
            "demo.password",
            "PasswordBox",
            "Passwort",
            new ScreenRect(
                work.X + (int)(work.Width * 0.16),
                work.Y + (int)(work.Height * 0.42),
                (int)(360 * scale),
                (int)(48 * scale)));
        var submit = Target(
            "demo.submit",
            "SubmitButton",
            "Anmelden",
            new ScreenRect(
                work.X + (int)(work.Width * 0.16),
                work.Y + (int)(work.Height * 0.56),
                (int)(180 * scale),
                (int)(44 * scale)));

        return new ActionSequence(
            "overlay-demo",
            "Demo: Anmeldung ausfüllen und bestätigen",
            mode,
            [
                new ActionStep(
                    "email",
                    AutomationAction.Click(email),
                    "E-Mail-Feld fokussieren",
                    ActionRisk.Low,
                    "Der Cursor steht im E-Mail-Feld."),
                new ActionStep(
                    "password",
                    AutomationAction.SetValue(password, "demo"),
                    "Passwortfeld ausfüllen",
                    ActionRisk.Critical,
                    "Das Passwortfeld ist befüllt."),
                new ActionStep(
                    "submit",
                    AutomationAction.Invoke(submit),
                    "Anmeldung bestätigen",
                    ActionRisk.High,
                    "Die Anmeldung wurde abgeschickt."),
            ]);
    }

    public static OverlayScene CreateDryRunScene(
        IReadOnlyList<MonitorLayout> monitors,
        int activeStepIndex) =>
        new OverlaySceneBuilder().BuildDryRunPreview(
            CreateSequence(Primary(monitors), CompanionMode.DryRun),
            activeStepIndex,
            monitors);

    public static OverlayScene CreateGuideScene(
        IReadOnlyList<MonitorLayout> monitors,
        int stepIndex) =>
        new OverlaySceneBuilder().BuildGuideStep(
            CreateSequence(Primary(monitors), CompanionMode.Guide),
            stepIndex,
            monitors);

    private static MonitorLayout Primary(IReadOnlyList<MonitorLayout> monitors)
    {
        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        return monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors[0];
    }

    private static TrackedTarget Target(
        string runtimeId,
        string automationId,
        string name,
        ScreenRect bounds) =>
        new(runtimeId, automationId, name, "Edit", bounds);
}
