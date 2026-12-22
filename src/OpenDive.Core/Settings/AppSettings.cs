using OpenDive.Core.Agent;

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

    public AgentSettings Agent { get; init; } = new();
}

public sealed record AgentSettings
{
    public AgentProviderKind ActiveProvider { get; init; } = AgentProviderKind.Ollama;

    public string OllamaBaseUrl { get; init; } = "http://localhost:11434";

    public string OllamaModel { get; init; } = "qwen2.5vl:7b";

    public string CloudModel { get; init; } = string.Empty;

    public string CustomBaseUrl { get; init; } = string.Empty;

    public string CodexCommand { get; init; } = "codex";

    public string CodexArguments { get; init; } = "exec --skip-git-repo-check -";

    public int MaxTurns { get; init; } = 12;

    public int MaxActionsPerTurn { get; init; } = 6;

    public double Temperature { get; init; } = 0.1;

    public int MaxOutputTokens { get; init; } = 2048;

    public bool AllowCloudScreenshots { get; init; }

    public bool EnableFastPath { get; init; } = true;
}

public sealed record GeneralSettings
{
    public bool StartMinimized { get; init; } = true;

    public string TogglePillHotkey { get; init; } = "Ctrl+Alt+D";
}

public sealed record PillSettings
{
    public int? Left { get; init; }

    public int? Top { get; init; }

    public bool HasSavedPosition => Left.HasValue && Top.HasValue;
}
