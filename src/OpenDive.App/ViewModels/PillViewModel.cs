using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenDive.App.Services;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Voice;

namespace OpenDive.App.ViewModels;

public sealed partial class PillModeOption : ObservableObject
{
    public PillModeOption(CompanionMode mode, string label, string description)
    {
        Mode = mode;
        Label = label;
        Description = description;
    }

    public CompanionMode Mode { get; }

    public string Label { get; }

    public string Description { get; }

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class PillViewModel : ObservableObject
{
    public const int WaveformBarCount = 18;
    private readonly AgentRuntimeService _agent;
    private readonly VoiceRuntimeService _voice;

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string _statusText = "Bereit";

    [ObservableProperty]
    private string _stateText = "Bereit";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusAccent))]
    private AgentState _state = AgentState.Idle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunButtonLabel))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseResumeLabel))]
    [NotifyPropertyChangedFor(nameof(PauseResumeGlyph))]
    private bool _isPaused;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MicrophoneTooltip))]
    private bool _isListening;

    [ObservableProperty]
    private string _providerText = "Ollama";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStep))]
    private string _stepText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<float> _waveformLevels = new float[WaveformBarCount];

    [ObservableProperty]
    private string _voiceStatusText = string.Empty;

    [ObservableProperty]
    private CompanionMode _selectedMode = CompanionMode.Drive;

    // Safety Confirmation Gate (owned by PillConfirmationService).
    [ObservableProperty]
    private bool _isAwaitingConfirmation;

    [ObservableProperty]
    private string _confirmationTitle = string.Empty;

    [ObservableProperty]
    private string _confirmationSummary = string.Empty;

    [ObservableProperty]
    private string _confirmationDetails = string.Empty;

    [ObservableProperty]
    private string _confirmationRiskText = string.Empty;

    [ObservableProperty]
    private string _confirmationRiskAccent = "#FFB957";

    [ObservableProperty]
    private string _confirmationCountdown = string.Empty;

    public PillViewModel(AgentRuntimeService agent, VoiceRuntimeService voice)
    {
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        _voice = voice ?? throw new ArgumentNullException(nameof(voice));
        Modes =
        [
            new PillModeOption(CompanionMode.Drive, "Drive", "Volle Steuerung mit Safety-Gates"),
            new PillModeOption(CompanionMode.DryRun, "DryRun", "Ablauf planen und im Overlay zeigen, ohne Eingaben"),
            new PillModeOption(CompanionMode.Background, "Background", "Nur UI Automation im Zielfenster, ohne Fokusdiebstahl"),
            new PillModeOption(CompanionMode.Guide, "Guide", "Visuelle Hinweise statt eigener Klicks"),
        ];
        Modes[0].IsActive = true;
        ProviderText = _agent.ProviderText;
        _agent.StatusChanged += OnAgentStatusChanged;
        _agent.SettingsChanged += OnAgentSettingsChanged;
        _voice.StatusChanged += OnVoiceStatusChanged;
        _voice.LevelsChanged += OnVoiceLevelsChanged;
        _voice.TranscriptReady += OnVoiceTranscriptReady;
    }

    public event EventHandler? HideRequested;

    public event EventHandler<bool>? ConfirmationDecision;

    public IReadOnlyList<PillModeOption> Modes { get; }

    public string RunButtonLabel => IsRunning ? "Senden" : "Starten";

    public string PauseResumeLabel => IsPaused ? "Fortsetzen" : "Pause";

    public string PauseResumeGlyph => IsPaused ? "▶" : "❚❚";

    public string MicrophoneTooltip => IsListening ? "Spracheingabe stoppen" : "Spracheingabe starten";

    public bool HasStep => StepText.Length > 0;

    public string StatusAccent => State switch
    {
        AgentState.AwaitingConfirmation => "#FFB957",
        AgentState.Failed or AgentState.Unverified => "#FF6B6B",
        AgentState.Completed => "#34D399",
        AgentState.Paused or AgentState.NeedsUser => "#FFB957",
        AgentState.Observing or AgentState.Planning or AgentState.Executing or AgentState.Verifying
            or AgentState.Preparing => "#8AEBFF",
        _ => "#A1A7B8",
    };

    public void SetStatus(string status) => StatusText = status;

    /// <summary>Applies a runtime status. Confirmation gate state is owned separately.</summary>
    public void ApplyStatus(AgentRuntimeStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        State = status.State;
        StateText = DescribeState(status.State);
        StatusText = string.Equals(status.Message, StateText, StringComparison.Ordinal)
            ? string.Empty
            : status.Message;
        IsRunning = status.IsRunning;
        IsPaused = status.IsPaused;
        StepText = status.StepIndex > 0 ? $"Schritt {status.StepIndex}" : string.Empty;
        if (!string.IsNullOrWhiteSpace(status.ProviderText))
        {
            ProviderText = status.ProviderText;
        }

        if (status.IsRunning)
        {
            foreach (var mode in Modes)
            {
                mode.IsActive = mode.Mode == status.Mode;
            }
        }
    }

    public void ShowConfirmation(ConfirmationRequest request, int seconds)
    {
        ArgumentNullException.ThrowIfNull(request);
        ConfirmationTitle = request.Title;
        ConfirmationSummary = request.Summary;
        ConfirmationDetails = request.Details;
        ConfirmationRiskText = request.Risk.ToString().ToUpperInvariant();
        ConfirmationRiskAccent = request.Risk switch
        {
            ActionRisk.Critical => "#FF6B6B",
            ActionRisk.High => "#FFB957",
            _ => "#FBBF24",
        };
        ConfirmationCountdown = $"Auto-Deny in {seconds}s";
        IsAwaitingConfirmation = true;
    }

    public void UpdateConfirmationCountdown(int seconds) =>
        ConfirmationCountdown = seconds <= 0 ? "Zeit abgelaufen" : $"Auto-Deny in {seconds}s";

    public void HideConfirmation()
    {
        IsAwaitingConfirmation = false;
        ConfirmationTitle = string.Empty;
        ConfirmationSummary = string.Empty;
        ConfirmationDetails = string.Empty;
        ConfirmationRiskText = string.Empty;
        ConfirmationCountdown = string.Empty;
    }

    [RelayCommand]
    private void SelectMode(PillModeOption? option)
    {
        if (option is null || IsRunning)
        {
            return;
        }

        SelectedMode = option.Mode;
        foreach (var mode in Modes)
        {
            mode.IsActive = mode == option;
        }
    }

    [RelayCommand]
    private void Run()
    {
        var text = InputText.Trim();
        if (text.Length == 0)
        {
            return;
        }

        InputText = string.Empty;
        if (IsRunning)
        {
            _agent.SendUserInstruction(text);
            return;
        }

        _ = RunCoreAsync(text);
    }

    private async Task RunCoreAsync(string goal)
    {
        try
        {
            await _agent.StartAsync(goal, SelectedMode);
        }
        catch (OperationCanceledException)
        {
            // A cancelled session is reported through the agent status stream.
        }
        catch (Exception exception)
        {
            StateText = "Fehler";
            StatusText = exception.Message;
        }
    }

    [RelayCommand]
    private void Stop()
    {
        _voice.StopSpeaking();
        _agent.Stop();
    }

    [RelayCommand]
    private void PauseResume() => _agent.TogglePause();

    [RelayCommand]
    private async Task ToggleMicrophoneAsync() => await _voice.ToggleListeningAsync();

    [RelayCommand]
    private void ApproveConfirmation() => ConfirmationDecision?.Invoke(this, true);

    [RelayCommand]
    private void DenyConfirmation() => ConfirmationDecision?.Invoke(this, false);

    [RelayCommand]
    private void Hide() => HideRequested?.Invoke(this, EventArgs.Empty);

    private void OnAgentStatusChanged(object? sender, AgentRuntimeStatus status) => ApplyStatus(status);

    private void OnAgentSettingsChanged(object? sender, EventArgs e) => ProviderText = _agent.ProviderText;

    private void OnVoiceStatusChanged(object? sender, VoiceStatus status)
    {
        IsListening = status.IsListening;
        VoiceStatusText = status.Message;
        WaveformLevels = status.IsListening
            ? WaveformLevels
            : new float[WaveformBarCount];
    }

    private void OnVoiceLevelsChanged(object? sender, IReadOnlyList<float> levels) => WaveformLevels = levels;

    private void OnVoiceTranscriptReady(object? sender, string text) => InputText = text;

    private static string DescribeState(AgentState state) => state switch
    {
        AgentState.Idle => "Bereit",
        AgentState.Preparing => "Vorbereitung",
        AgentState.Observing => "Beobachtung",
        AgentState.Planning => "Planung",
        AgentState.AwaitingConfirmation => "Bestätigung",
        AgentState.Executing => "Ausführung",
        AgentState.Verifying => "Verifikation",
        AgentState.Paused => "Pausiert",
        AgentState.Completed => "Erledigt",
        AgentState.NeedsUser => "Rückfrage",
        AgentState.Unverified => "Unverifiziert",
        AgentState.Failed => "Fehler",
        AgentState.Stopped => "Gestoppt",
        _ => state.ToString(),
    };
}
