using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenDive.Agent.Providers;
using OpenDive.App.Services;
using OpenDive.Core;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Sessions;
using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;
using OpenDive.Platform.Sessions;
using OpenDive.Voice.Transcription;

namespace OpenDive.App.ViewModels;

public enum SettingsSection
{
    General,
    Models,
    Voice,
    Safety,
    Instructions,
    Hotkeys,
    Privacy,
    History,
    About,
}

public sealed record SettingsSectionItem(SettingsSection Section, string Label);

public sealed record ProviderOption(AgentProviderKind Kind, string Label);

public sealed partial class SettingsWindowViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly ISecretStore _secretStore;
    private readonly ProviderFactory _providerFactory;
    private readonly ISpeechSynthesizer _synthesizer;
    private readonly ModelDownloadService _downloader;
    private readonly SessionHistoryStore _history;
    private AppSettings _settings;

    [ObservableProperty]
    private SettingsSectionItem _selectedSectionItem;

    [ObservableProperty]
    private ProviderOption _selectedProviderOption;

    [ObservableProperty]
    private bool _startMinimized;

    [ObservableProperty]
    private string _togglePillHotkey = string.Empty;

    [ObservableProperty]
    private string _ollamaBaseUrl = string.Empty;

    [ObservableProperty]
    private string _ollamaModel = string.Empty;

    [ObservableProperty]
    private string _ollamaStatusText = "Status wird geprüft …";

    [ObservableProperty]
    private string _ollamaStatusAccent = "#A1A7B8";

    [ObservableProperty]
    private ModelDescriptor? _selectedOllamaModel;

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
    private bool _enableMcpServer;

    [ObservableProperty]
    private string _customInstructions = string.Empty;

    [ObservableProperty]
    private InputSpeedProfile _selectedSpeed = InputSpeedProfile.Balanced;

    [ObservableProperty]
    private int _maxTurns = 12;

    [ObservableProperty]
    private int _maxActionsPerTurn = 6;

    [ObservableProperty]
    private double _temperature = 0.1;

    [ObservableProperty]
    private int _maxOutputTokens = 2048;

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
    private bool _enableBargeIn;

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

    [ObservableProperty]
    private string _historySummaryText = "Noch keine Aufgaben aufgezeichnet.";

    [ObservableProperty]
    private string _historyStatus = string.Empty;

    public SettingsWindowViewModel(
        AppPaths paths,
        AppSettings settings,
        ISettingsStore settingsStore,
        ISecretStore secretStore,
        ProviderFactory providerFactory,
        ISpeechSynthesizer synthesizer,
        ModelDownloadService downloader,
        SessionHistoryStore history)
    {
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _secretStore = secretStore ?? throw new ArgumentNullException(nameof(secretStore));
        _providerFactory = providerFactory ?? throw new ArgumentNullException(nameof(providerFactory));
        _synthesizer = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _history = history ?? throw new ArgumentNullException(nameof(history));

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
        Sections =
        [
            new(SettingsSection.General, "Allgemein"),
            new(SettingsSection.Models, "Modelle & Provider"),
            new(SettingsSection.Voice, "Voice & Audio"),
            new(SettingsSection.Safety, "Safety & Speed"),
            new(SettingsSection.Instructions, "Custom Instructions"),
            new(SettingsSection.Hotkeys, "Hotkeys"),
            new(SettingsSection.Privacy, "Privacy"),
            new(SettingsSection.History, "Session-History"),
            new(SettingsSection.About, "Über OpenDive"),
        ];
        _selectedSectionItem = Sections[0];
        _selectedProviderOption = Providers.First(option => option.Kind == settings.Agent.ActiveProvider);
        _startMinimized = settings.General.StartMinimized;
        _togglePillHotkey = settings.General.TogglePillHotkey;
        _customInstructions = settings.General.CustomInstructions;
        _enableMcpServer = settings.General.EnableMcpServer;
        _ollamaBaseUrl = settings.Agent.OllamaBaseUrl;
        _ollamaModel = settings.Agent.OllamaModel;
        _cloudModel = settings.Agent.CloudModel;
        _customBaseUrl = settings.Agent.CustomBaseUrl;
        _codexCommand = settings.Agent.CodexCommand;
        _codexArguments = settings.Agent.CodexArguments;
        _allowCloudScreenshots = settings.Agent.AllowCloudScreenshots;
        _enableFastPath = settings.Agent.EnableFastPath;
        _selectedSpeed = settings.Agent.Speed;
        _maxTurns = settings.Agent.MaxTurns;
        _maxActionsPerTurn = settings.Agent.MaxActionsPerTurn;
        _temperature = settings.Agent.Temperature;
        _maxOutputTokens = settings.Agent.MaxOutputTokens;
        _enableVoiceInput = settings.Voice.EnableVoiceInput;
        _enableTextToSpeech = settings.Voice.EnableTextToSpeech;
        _enableBargeIn = settings.Voice.EnableBargeIn;
        _whisperModel = settings.Voice.WhisperModel;
        _whisperLanguage = settings.Voice.WhisperLanguage;
        _sileroVadModel = settings.Voice.SileroVadModel;
        _sherpaModelDirectory = settings.Voice.SherpaModelDirectory;
        _transcriptionBackend = settings.Voice.TranscriptionBackend;
        _voiceThreads = settings.Voice.Threads;
        foreach (var entry in ModelCatalog.Entries)
        {
            ModelDownloadItems.Add(new ModelDownloadItem(entry, _downloader.IsInstalled(entry)));
        }

        RefreshVoiceAvailability();
    }

    public event EventHandler<AppSettings>? Saved;

    public AppPaths Paths { get; }

    public string VersionText { get; }

    public IReadOnlyList<SettingsSectionItem> Sections { get; }

    public IReadOnlyList<ProviderOption> Providers { get; }

    public IReadOnlyList<string> TranscriptionBackends { get; } = ["Whisper", "SherpaOnnx"];

    public IReadOnlyList<InputSpeedProfile> SpeedOptions { get; } = Enum.GetValues<InputSpeedProfile>();

    public ObservableCollection<ModelDescriptor> DiscoveredModels { get; } = [];

    public ObservableCollection<ModelDescriptor> OllamaModels { get; } = [];

    public ObservableCollection<ModelDownloadItem> ModelDownloadItems { get; } = [];

    public ObservableCollection<SessionHistoryEntry> History { get; } = [];

    public AgentProviderKind SelectedProvider => SelectedProviderOption.Kind;

    public bool IsOllama => SelectedProvider == AgentProviderKind.Ollama;

    public bool IsCodexCli => SelectedProvider == AgentProviderKind.CodexCli;

    public bool IsCustomOpenAi => SelectedProvider == AgentProviderKind.CustomOpenAI;

    public bool NeedsApiKey => SelectedProvider is not (AgentProviderKind.Ollama or AgentProviderKind.CodexCli);

    public bool HasModelConfigurationFields => NeedsApiKey || IsCustomOpenAi || IsCodexCli;

    public string ApiKeyLabel => NeedsApiKey
        ? $"API-Key für {SelectedProviderOption.Label}"
        : "Dieser Provider benötigt keinen API-Key.";

    public string SettingsFolderText => Paths.RootDirectory;

    public async Task InitializeAsync()
    {
        await RefreshSecretStatusAsync();
        await TestOllamaAsync();
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        _settings = _settings with
        {
            General = _settings.General with
            {
                StartMinimized = StartMinimized,
                TogglePillHotkey = TogglePillHotkey.Trim(),
                CustomInstructions = CustomInstructions.Trim(),
                EnableMcpServer = EnableMcpServer,
            },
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
                Speed = SelectedSpeed,
                MaxTurns = Math.Clamp(MaxTurns, 1, 100),
                MaxActionsPerTurn = Math.Clamp(MaxActionsPerTurn, 1, 50),
                Temperature = Math.Clamp(Temperature, 0, 2),
                MaxOutputTokens = Math.Clamp(MaxOutputTokens, 64, 32768),
            },
            Voice = _settings.Voice with
            {
                EnableVoiceInput = EnableVoiceInput,
                EnableTextToSpeech = EnableTextToSpeech,
                EnableBargeIn = EnableBargeIn,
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

    [RelayCommand]
    private async Task TestOllamaAsync()
    {
        OllamaStatusText = "Prüfe Verbindung …";
        OllamaStatusAccent = "#A1A7B8";
        try
        {
            var discovery = _providerFactory.CreateOllamaDiscovery(CurrentAgentSettings());
            var models = await discovery.ListModelsAsync().ConfigureAwait(true);
            OllamaModels.Clear();
            foreach (var model in models.OrderBy(model => model.Id, StringComparer.OrdinalIgnoreCase))
            {
                OllamaModels.Add(model);
            }

            SelectedOllamaModel = OllamaModels.FirstOrDefault(
                model => string.Equals(model.Id, OllamaModel, StringComparison.OrdinalIgnoreCase));
            OllamaStatusText = models.Count == 0
                ? "Verbunden · keine Modelle installiert"
                : $"Verbunden · {models.Count} Modell(e)";
            OllamaStatusAccent = "#34D399";
            ModelDiscoveryStatus = models.Count == 0
                ? "Ollama ist erreichbar, aber es sind keine Modelle installiert."
                : $"{models.Count} Modell(e) über /api/tags gefunden.";
        }
        catch (Exception exception)
        {
            OllamaStatusText = "Nicht erreichbar";
            OllamaStatusAccent = "#FF6B6B";
            ModelDiscoveryStatus = exception.Message;
        }
    }

    [RelayCommand]
    private async Task DownloadModelAsync(ModelDownloadItem? item)
    {
        if (item is null || item.IsBusy || item.IsInstalled)
        {
            return;
        }

        item.IsBusy = true;
        try
        {
            var progress = new Progress<ModelDownloadProgress>(update => item.Apply(update));
            var result = await _downloader.InstallAsync(item.Entry, progress).ConfigureAwait(true);
            item.IsInstalled = result.Success;
            item.Status = result.Message;
            if (result.Success)
            {
                ApplyDownloadedModel(item.Entry);
                RefreshVoiceAvailability();
            }
        }
        catch (OperationCanceledException)
        {
            item.Status = "Abgebrochen";
        }
        catch (Exception exception)
        {
            item.Status = $"Fehler: {exception.Message}";
        }
        finally
        {
            item.IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DownloadRecommendedAsync()
    {
        foreach (var item in ModelDownloadItems.Where(item => !item.IsInstalled && !item.IsBusy).ToArray())
        {
            await DownloadModelAsync(item).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task TestSpeechAsync()
    {
        if (!_synthesizer.IsAvailable)
        {
            VoiceTestStatus = "Windows-SAPI ist nicht verfügbar.";
            return;
        }

        VoiceTestStatus = "Testansage läuft …";
        try
        {
            await _synthesizer
                .SpeakAsync("Hallo, ich bin OpenDive. Die lokale Sprachausgabe funktioniert.")
                .ConfigureAwait(true);
            VoiceTestStatus = "Testansage beendet.";
        }
        catch (Exception exception)
        {
            VoiceTestStatus = $"Testansage fehlgeschlagen: {exception.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteApiKeyAsync()
    {
        if (!NeedsApiKey)
        {
            return;
        }

        await _secretStore.DeleteAsync(ProviderSecretNames.For(SelectedProvider)).ConfigureAwait(true);
        SecretStatus = "API-Key gelöscht.";
    }

    [RelayCommand]
    private async Task RefreshHistoryAsync() => await LoadHistoryAsync().ConfigureAwait(true);

    [RelayCommand]
    private async Task ClearHistoryAsync()
    {
        await _history.ClearAsync().ConfigureAwait(true);
        History.Clear();
        HistorySummaryText = "Noch keine Aufgaben aufgezeichnet.";
        HistoryStatus = "Session-History gelöscht.";
    }

    [RelayCommand]
    private void AddInstructionPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset))
        {
            return;
        }

        CustomInstructions = string.IsNullOrWhiteSpace(CustomInstructions)
            ? preset
            : $"{CustomInstructions.TrimEnd()}\n{preset}";
    }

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

    public async Task LoadHistoryAsync()
    {
        var entries = await _history.LoadAsync().ConfigureAwait(true);
        History.Clear();
        foreach (var entry in entries)
        {
            History.Add(entry);
        }

        var summary = SessionHistoryStore.Summarize(entries);
        HistorySummaryText = entries.Count == 0
            ? "Noch keine Aufgaben aufgezeichnet."
            : $"{summary.Count} Aufgaben · Erfolgsrate {summary.SuccessRate:P0} · Ø {summary.AverageDuration.TotalSeconds:0.0}s · gesamt {summary.TotalDuration.TotalMinutes:0.0} min";
        HistoryStatus = string.Empty;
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

        await _secretStore.SetAsync(ProviderSecretNames.For(SelectedProvider), value).ConfigureAwait(true);
        SecretStatus = "API-Key DPAPI-geschützt gespeichert.";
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

    public async Task DiscoverOllamaModelsAsync() => await TestOllamaAsync().ConfigureAwait(true);

    partial void OnSelectedSectionItemChanged(SettingsSectionItem value)
    {
        if (value.Section == SettingsSection.History)
        {
            _ = LoadHistoryAsync();
        }
    }

    partial void OnSelectedProviderOptionChanged(ProviderOption value)
    {
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(IsOllama));
        OnPropertyChanged(nameof(IsCodexCli));
        OnPropertyChanged(nameof(IsCustomOpenAi));
        OnPropertyChanged(nameof(NeedsApiKey));
        OnPropertyChanged(nameof(HasModelConfigurationFields));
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

    partial void OnSelectedOllamaModelChanged(ModelDescriptor? value)
    {
        if (value is not null)
        {
            OllamaModel = value.Id;
        }
    }

    partial void OnWhisperModelChanged(string value) => RefreshVoiceAvailability();

    partial void OnSileroVadModelChanged(string value) => RefreshVoiceAvailability();

    partial void OnSherpaModelDirectoryChanged(string value) => RefreshVoiceAvailability();

    private void ApplyDownloadedModel(ModelCatalogEntry entry)
    {
        switch (entry.Id)
        {
            case "whisper-base":
            case "whisper-small":
                WhisperModel = entry.FileName;
                break;
            case "silero-vad":
                SileroVadModel = entry.FileName;
                break;
            case "parakeet-tdt-v3":
                SherpaModelDirectory = entry.TargetDirectory ?? entry.FileName;
                break;
        }
    }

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
}
