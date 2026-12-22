using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenDive.Agent.Providers;
using OpenDive.App.Services;
using OpenDive.Core.Agent;
using OpenDive.Core.Settings;
using OpenDive.Platform;

namespace OpenDive.App.ViewModels;

public enum OnboardingStep
{
    Welcome,
    Provider,
    Voice,
}

/// <summary>First-run assistant: local-first intro, provider/model setup and voice opt-in.</summary>
public sealed partial class OnboardingViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly ProviderFactory _providerFactory;
    private readonly ModelDownloadService _downloader;
    private AppSettings _settings;

    [ObservableProperty]
    private OnboardingStep _step = OnboardingStep.Welcome;

    [ObservableProperty]
    private string _ollamaStatusText = "Noch nicht geprüft";

    [ObservableProperty]
    private string _ollamaStatusAccent = "#A1A7B8";

    [ObservableProperty]
    private string _ollamaBaseUrl = "http://localhost:11434";

    [ObservableProperty]
    private string _ollamaModel = "qwen2.5vl:7b";

    [ObservableProperty]
    private bool _enableVoiceInput = true;

    [ObservableProperty]
    private bool _enableTextToSpeech;

    [ObservableProperty]
    private string _finishStatus = string.Empty;

    public OnboardingViewModel(
        AppSettings settings,
        ISettingsStore settingsStore,
        ProviderFactory providerFactory,
        ModelDownloadService downloader)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _providerFactory = providerFactory ?? throw new ArgumentNullException(nameof(providerFactory));
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _ollamaBaseUrl = settings.Agent.OllamaBaseUrl;
        _ollamaModel = settings.Agent.OllamaModel;
        _enableVoiceInput = settings.Voice.EnableVoiceInput;
        _enableTextToSpeech = settings.Voice.EnableTextToSpeech;
        foreach (var entry in ModelCatalog.Entries)
        {
            ModelDownloadItems.Add(new ModelDownloadItem(entry, _downloader.IsInstalled(entry)));
        }
    }

    public event EventHandler<AppSettings>? Completed;

    public ObservableCollection<ModelDownloadItem> ModelDownloadItems { get; } = [];

    public string StepText => Step switch
    {
        OnboardingStep.Welcome => "Willkommen",
        OnboardingStep.Provider => "Modelle & Provider",
        _ => "Voice & Abschluss",
    };

    public string ProgressText => $"Schritt {(int)Step + 1} von 3";

    public bool IsFirstStep => Step == OnboardingStep.Welcome;

    public string NextLabel => Step == OnboardingStep.Voice ? "Los geht's" : "Weiter";

    [RelayCommand]
    private void Next()
    {
        if (Step == OnboardingStep.Voice)
        {
            _ = FinishAsync();
            return;
        }

        Step = Step == OnboardingStep.Welcome ? OnboardingStep.Provider : OnboardingStep.Voice;
    }

    [RelayCommand]
    private void Back()
    {
        Step = Step switch
        {
            OnboardingStep.Voice => OnboardingStep.Provider,
            OnboardingStep.Provider => OnboardingStep.Welcome,
            _ => OnboardingStep.Welcome,
        };
    }

    [RelayCommand]
    private async Task TestOllamaAsync()
    {
        OllamaStatusText = "Prüfe …";
        OllamaStatusAccent = "#A1A7B8";
        try
        {
            var discovery = _providerFactory.CreateOllamaDiscovery(_settings.Agent with
            {
                OllamaBaseUrl = OllamaBaseUrl.Trim(),
                OllamaModel = OllamaModel.Trim(),
            });
            var models = await discovery.ListModelsAsync().ConfigureAwait(true);
            OllamaStatusText = models.Count == 0
                ? "Verbunden · keine Modelle installiert"
                : $"Verbunden · {models.Count} Modell(e)";
            OllamaStatusAccent = "#34D399";
        }
        catch (Exception exception)
        {
            OllamaStatusText = $"Nicht erreichbar: {exception.Message}";
            OllamaStatusAccent = "#FF6B6B";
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

    private async Task FinishAsync()
    {
        FinishStatus = "Speichern …";
        _settings = _settings with
        {
            General = _settings.General with { HasCompletedOnboarding = true },
            Agent = _settings.Agent with
            {
                OllamaBaseUrl = OllamaBaseUrl.Trim(),
                OllamaModel = OllamaModel.Trim(),
            },
            Voice = _settings.Voice with
            {
                EnableVoiceInput = EnableVoiceInput,
                EnableTextToSpeech = EnableTextToSpeech,
            },
        };
        await _settingsStore.SaveAsync(_settings).ConfigureAwait(true);
        FinishStatus = string.Empty;
        Completed?.Invoke(this, _settings);
    }

    partial void OnStepChanged(OnboardingStep value)
    {
        OnPropertyChanged(nameof(StepText));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(IsFirstStep));
        OnPropertyChanged(nameof(NextLabel));
    }
}
