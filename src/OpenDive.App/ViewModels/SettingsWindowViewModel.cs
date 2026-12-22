using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenDive.Agent.Providers;
using OpenDive.Core;
using OpenDive.Core.Agent;
using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;
using OpenDive.Voice.Transcription;

namespace OpenDive.App.ViewModels;

public sealed record ProviderOption(AgentProviderKind Kind, string Label);

public sealed partial class SettingsWindowViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly ISecretStore _secretStore;
    private readonly ProviderFactory _providerFactory;
    private readonly ISpeechSynthesizer _synthesizer;
    private AppSettings _settings;

    [ObservableProperty]
    private ProviderOption _selectedProviderOption;

    [ObservableProperty]
    private string _ollamaBaseUrl = string.Empty;

    [ObservableProperty]
    private string _ollamaModel = string.Empty;

    [ObservableProperty]
    private string _cloudModel = string.Empty;

    [ObservableProperty]
    private string _customBaseUrl = string.Empty;

    [ObservableProperty]
    private string _codexCommand = string.Empty;

    [ObservableProperty]
    private string _codexArguments = string.Empty;

    [ObservableProperty]
    private bool _allowCloudScreenshots;

    [ObservableProperty]
    private bool _enableFastPath;

    [ObservableProperty]
    private string _saveStatus = string.Empty;

    [ObservableProperty]
    private string _secretStatus = string.Empty;

    [ObservableProperty]
    private string _modelDiscoveryStatus = string.Empty;

    [ObservableProperty]
    private ModelDescriptor? _selectedDiscoveredModel;

    [ObservableProperty]
    private bool _enableVoiceInput;

    [ObservableProperty]
    private bool _enableTextToSpeech;

    [ObservableProperty]
    private string _whisperModel = string.Empty;

    [ObservableProperty]
    private string _whisperLanguage = "auto";

    [ObservableProperty]
    private string _sileroVadModel = string.Empty;

    [ObservableProperty]
    private string _sherpaModelDirectory = string.Empty;

    [ObservableProperty]
    private string _transcriptionBackend = "Whisper";

    [ObservableProperty]
    private int _voiceThreads = 4;

    [ObservableProperty]
    private string _voiceStatusText = string.Empty;

    [ObservableProperty]
    private string _voiceTestStatus = string.Empty;

    public SettingsWindowViewModel(
        AppPaths paths,
        AppSettings settings,
        ISettingsStore settingsStore,
        ISecretStore secretStore,
        ProviderFactory providerFactory,
        ISpeechSynthesizer synthesizer)
    {
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _secretStore = secretStore ?? throw new ArgumentNullException(nameof(secretStore));
        _providerFactory = providerFactory ?? throw new ArgumentNullException(nameof(providerFactory));
        _synthesizer = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
        HotkeyText = settings.General.TogglePillHotkey;
        VersionText = $"{AppInfo.Name} {AppInfo.VersionText}";
        Providers =
        [
            new ProviderOption(AgentProviderKind.Ollama, "Ollama (lokal)"),
            new ProviderOption(AgentProviderKind.OpenAI, "OpenAI"),
            new ProviderOption(AgentProviderKind.Anthropic, "Anthropic"),
            new ProviderOption(AgentProviderKind.Gemini, "Google Gemini"),
            new ProviderOption(AgentProviderKind.OpenRouter, "OpenRouter"),
            new ProviderOption(AgentProviderKind.CustomOpenAI, "Custom (OpenAI-kompatibel)"),
            new ProviderOption(AgentProviderKind.CodexCli, "Codex CLI"),
        ];
        _selectedProviderOption = Providers.First(option => option.Kind == settings.Agent.ActiveProvider);
        _ollamaBaseUrl = settings.Agent.OllamaBaseUrl;
        _ollamaModel = settings.Agent.OllamaModel;
        _cloudModel = settings.Agent.CloudModel;
        _customBaseUrl = settings.Agent.CustomBaseUrl;
        _codexCommand = settings.Agent.CodexCommand;
        _codexArguments = settings.Agent.CodexArguments;
        _allowCloudScreenshots = settings.Agent.AllowCloudScreenshots;
        _enableFastPath = settings.Agent.EnableFastPath;
        _enableVoiceInput = settings.Voice.EnableVoiceInput;
        _enableTextToSpeech = settings.Voice.EnableTextToSpeech;
        _whisperModel = settings.Voice.WhisperModel;
        _whisperLanguage = settings.Voice.WhisperLanguage;
        _sileroVadModel = settings.Voice.SileroVadModel;
        _sherpaModelDirectory = settings.Voice.SherpaModelDirectory;
        _transcriptionBackend = settings.Voice.TranscriptionBackend;
        _voiceThreads = settings.Voice.Threads;
        RefreshVoiceAvailability();
    }

    public event EventHandler<AppSettings>? Saved;

    public AppPaths Paths { get; }

    public string HotkeyText { get; }

    public string VersionText { get; }

    public IReadOnlyList<ProviderOption> Providers { get; }

    public IReadOnlyList<string> TranscriptionBackends { get; } = ["Whisper", "SherpaOnnx"];

    public ObservableCollection<ModelDescriptor> DiscoveredModels { get; } = [];

    public AgentProviderKind SelectedProvider => SelectedProviderOption.Kind;

    public bool IsOllama => SelectedProvider == AgentProviderKind.Ollama;

    public bool IsCodexCli => SelectedProvider == AgentProviderKind.CodexCli;

    public bool IsCustomOpenAi => SelectedProvider == AgentProviderKind.CustomOpenAI;

    public bool NeedsApiKey => SelectedProvider is not (AgentProviderKind.Ollama or AgentProviderKind.CodexCli);

    public string ApiKeyLabel => NeedsApiKey
        ? $"API-Key für {SelectedProviderOption.Label}"
        : "Dieser Provider benötigt keinen API-Key.";

    public async Task SaveAsync()
    {
        _settings = _settings with
        {
            Agent = _settings.Agent with
            {
                ActiveProvider = SelectedProvider,
                OllamaBaseUrl = OllamaBaseUrl.Trim(),
                OllamaModel = OllamaModel.Trim(),
                CloudModel = CloudModel.Trim(),
                CustomBaseUrl = CustomBaseUrl.Trim(),
                CodexCommand = CodexCommand.Trim(),
                CodexArguments = CodexArguments.Trim(),
                AllowCloudScreenshots = AllowCloudScreenshots,
                EnableFastPath = EnableFastPath,
            },
            Voice = _settings.Voice with
            {
                EnableVoiceInput = EnableVoiceInput,
                EnableTextToSpeech = EnableTextToSpeech,
                WhisperModel = WhisperModel.Trim(),
                WhisperLanguage = WhisperLanguage.Trim(),
                SileroVadModel = SileroVadModel.Trim(),
                SherpaModelDirectory = SherpaModelDirectory.Trim(),
                TranscriptionBackend = TranscriptionBackend,
                Threads = Math.Clamp(VoiceThreads, 1, 16),
            },
        };
        await _settingsStore.SaveAsync(_settings).ConfigureAwait(true);
        SaveStatus = "Einstellungen gespeichert.";
        Saved?.Invoke(this, _settings);
    }

    public async Task SaveApiKeyAsync(string value)
    {
        if (!NeedsApiKey)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            SecretStatus = "Der API-Key ist leer.";
            return;
        }

        await _secretStore.SetAsync(ProviderSecretNames.For(SelectedProvider), value)
            .ConfigureAwait(true);
        SecretStatus = "API-Key DPAPI-geschützt gespeichert.";
    }

    public async Task DeleteApiKeyAsync()
    {
        if (!NeedsApiKey)
        {
            return;
        }

        await _secretStore.DeleteAsync(ProviderSecretNames.For(SelectedProvider)).ConfigureAwait(true);
        SecretStatus = "API-Key gelöscht.";
    }

    public async Task RefreshSecretStatusAsync()
    {
        if (!NeedsApiKey)
        {
            SecretStatus = string.Empty;
            return;
        }

        try
        {
            var existing = await _secretStore.GetAsync(ProviderSecretNames.For(SelectedProvider))
                .ConfigureAwait(true);
            SecretStatus = string.IsNullOrEmpty(existing)
                ? "Kein API-Key gespeichert."
                : "Ein API-Key ist gespeichert.";
        }
        catch (Exception exception)
        {
            SecretStatus = $"API-Key-Status nicht lesbar: {exception.Message}";
        }
    }

    public async Task DiscoverOllamaModelsAsync()
    {
        ModelDiscoveryStatus = "Lade Modelle von Ollama …";
        try
        {
            var discovery = _providerFactory.CreateOllamaDiscovery(CurrentAgentSettings());
            var models = await discovery.ListModelsAsync().ConfigureAwait(true);
            DiscoveredModels.Clear();
            foreach (var model in models)
            {
                DiscoveredModels.Add(model);
            }

            ModelDiscoveryStatus = models.Count == 0
                ? "Ollama ist erreichbar, aber es sind keine Modelle installiert."
                : $"{models.Count} Modell(e) gefunden.";
        }
        catch (Exception exception)
        {
            ModelDiscoveryStatus = $"Ollama nicht erreichbar: {exception.Message}";
        }
    }

    partial void OnSelectedProviderOptionChanged(ProviderOption value)
    {
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(IsOllama));
        OnPropertyChanged(nameof(IsCodexCli));
        OnPropertyChanged(nameof(IsCustomOpenAi));
        OnPropertyChanged(nameof(NeedsApiKey));
        OnPropertyChanged(nameof(ApiKeyLabel));
        _ = RefreshSecretStatusAsync();
    }

    partial void OnSelectedDiscoveredModelChanged(ModelDescriptor? value)
    {
        if (value is not null)
        {
            OllamaModel = value.Id;
        }
    }

    partial void OnWhisperModelChanged(string value) => RefreshVoiceAvailability();

    partial void OnSileroVadModelChanged(string value) => RefreshVoiceAvailability();

    partial void OnSherpaModelDirectoryChanged(string value) => RefreshVoiceAvailability();

    private AgentSettings CurrentAgentSettings() => _settings.Agent with
    {
        ActiveProvider = SelectedProvider,
        OllamaBaseUrl = OllamaBaseUrl.Trim(),
        OllamaModel = OllamaModel.Trim(),
        CloudModel = CloudModel.Trim(),
        CustomBaseUrl = CustomBaseUrl.Trim(),
        CodexCommand = CodexCommand.Trim(),
        CodexArguments = CodexArguments.Trim(),
    };

    public void RefreshVoiceAvailability()
    {
        var models = Paths.ModelsDirectory;
        var whisper = TranscriberFactory.Resolve(models, WhisperModel);
        var silero = TranscriberFactory.Resolve(models, SileroVadModel);
        var sherpa = TranscriberFactory.Resolve(models, SherpaModelDirectory);
        VoiceStatusText = string.Join(
            "   ·   ",
            $"Whisper: {(File.Exists(whisper) ? "gefunden" : "fehlt")}",
            $"Silero-VAD: {(File.Exists(silero) ? "gefunden" : "fehlt (Energy-Fallback)")}",
            $"Sherpa: {(Directory.Exists(sherpa) ? "gefunden" : "fehlt")}");
        VoiceStatusText += $"   ·   Modelle: {models}";
    }

    public async Task TestSpeechAsync()
    {
        if (!_synthesizer.IsAvailable)
        {
            VoiceTestStatus = "Windows-SAPI ist nicht verfügbar.";
            return;
        }

        VoiceTestStatus = "Testansage läuft …";
        try
        {
            await _synthesizer.SpeakAsync("Hallo, ich bin OpenDive. Die lokale Sprachausgabe funktioniert.")
                .ConfigureAwait(true);
            VoiceTestStatus = "Testansage beendet.";
        }
        catch (Exception exception)
        {
            VoiceTestStatus = $"Testansage fehlgeschlagen: {exception.Message}";
        }
    }
}
