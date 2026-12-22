using OpenDive.Core.Agent;
using OpenDive.Core.Automation;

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

    public VoiceSettings Voice { get; init; } = new();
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

    public InputSpeedProfile Speed { get; init; } = InputSpeedProfile.Balanced;
}

public sealed record GeneralSettings
{
    public bool StartMinimized { get; init; } = true;

    public string TogglePillHotkey { get; init; } = "Ctrl+Alt+D";

    /// <summary>User preferences for the agent. Never a safety bypass.</summary>
    public string CustomInstructions { get; init; } = string.Empty;

    public bool HasCompletedOnboarding { get; init; }

    public bool EnableMcpServer { get; init; }
}

public sealed record PillSettings
{
    public int? Left { get; init; }

    public int? Top { get; init; }

    public bool HasSavedPosition => Left.HasValue && Top.HasValue;
}

/// <summary>
/// Voice pipeline configuration. Model files live in the app's models directory;
/// only names/paths are persisted here.
/// </summary>
public sealed record VoiceSettings
{
    public bool EnableVoiceInput { get; init; } = true;

    public bool EnableTextToSpeech { get; init; }

    /// <summary>"Whisper" or "SherpaOnnx".</summary>
    public string TranscriptionBackend { get; init; } = "Whisper";

    public string WhisperModel { get; init; } = "ggml-base.bin";

    /// <summary>"auto" or an ISO language code such as "de".</summary>
    public string WhisperLanguage { get; init; } = "auto";

    public string SileroVadModel { get; init; } = "silero_vad.onnx";

    public string SherpaModelDirectory { get; init; } = "parakeet-tdt-0.6b-v3";

    public bool EnableBargeIn { get; init; } = true;

    public int Threads { get; init; } = 4;
}
