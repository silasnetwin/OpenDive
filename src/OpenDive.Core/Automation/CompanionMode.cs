namespace OpenDive.Core.Automation;

/// <summary>
/// How OpenDive interacts with the desktop for a task. The modes are defined now so
/// later UI, overlay and agent phases can share one policy model.
/// </summary>
public enum CompanionMode
{
    /// <summary>Full foreground control with safety gates.</summary>
    Drive,

    /// <summary>Plan and annotate only; no mouse or keyboard input.</summary>
    DryRun,

    /// <summary>Target a specific window through UI Automation without stealing focus.</summary>
    Background,

    /// <summary>Guide the user visually without performing input.</summary>
    Guide,
}

public static class CompanionModeExtensions
{
    public static bool AllowsPhysicalInput(this CompanionMode mode) => mode == CompanionMode.Drive;

    public static bool AllowsUiAutomation(this CompanionMode mode) =>
        mode is CompanionMode.Drive or CompanionMode.Background;

    public static bool IsObservationOnly(this CompanionMode mode) =>
        mode is CompanionMode.DryRun or CompanionMode.Guide;
}
