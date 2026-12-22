namespace OpenDive.Core.Settings;

/// <summary>
/// Persisted, non-secret application settings. Secrets belong in the DPAPI-backed secret store.
/// </summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public GeneralSettings General { get; init; } = new();

    public PillSettings Pill { get; init; } = new();
}

public sealed record GeneralSettings
{
    public bool StartMinimized { get; init; } = true;

    public string TogglePillHotkey { get; init; } = "Ctrl+Shift+Space";
}

public sealed record PillSettings
{
    public int? Left { get; init; }

    public int? Top { get; init; }

    public bool HasSavedPosition => Left.HasValue && Top.HasValue;
}
