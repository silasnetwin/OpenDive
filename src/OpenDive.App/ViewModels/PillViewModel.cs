using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenDive.App.Services;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;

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
    private readonly AgentRuntimeService _agent;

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
    [NotifyPropertyChangedFor(nameof(CanPauseResume))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseResumeLabel))]
    [NotifyPropertyChangedFor(nameof(PauseResumeGlyph))]
    private bool _isPaused;

    [ObservableProperty]
    private bool _isAwaitingConfirmation;

    [ObservableProperty]
    private bool _isMicrophoneActive;

    [ObservableProperty]
    private string _providerText = "Ollama";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStep))]
    private string _stepText = string.Empty;

    [ObservableProperty]
    private string? _confirmationText;

    [ObservableProperty]
    private CompanionMode _selectedMode = CompanionMode.Drive;

    public PillViewModel(AgentRuntimeService agent)
    {
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        Modes =
        [
            new PillModeOption(CompanionMode.Drive, "Drive", "Volle Steuerung mit Safety-Gates"),
            new PillModeOption(CompanionMode.DryRun, "Dry Run", "Ablauf planen und im Overlay zeigen, ohne Eingaben"),
            new PillModeOption(CompanionMode.Background, "Background", "Nur UI Automation im Zielfenster, ohne Fokusdiebstahl"),
            new PillModeOption(CompanionMode.Guide, "Guide", "Visuelle Hinweise statt eigener Klicks"),
        ];
        Modes[0].IsActive = true;
        ProviderText = _agent.ProviderText;
        _agent.StatusChanged += OnAgentStatusChanged;
        _agent.SettingsChanged += OnAgentSettingsChanged;
    }

    public event EventHandler? HideRequested;

    public IReadOnlyList<PillModeOption> Modes { get; }

    public string RunButtonLabel => IsRunning ? "Senden" : "Starten";

    public string PauseResumeLabel => IsPaused ? "Fortsetzen" : "Pause";

    public string PauseResumeGlyph => IsPaused ? "▶" : "❚❚";

    public bool HasStep => StepText.Length > 0;

    public bool CanPauseResume => IsRunning;

    public string StatusAccent => State switch
    {
        AgentState.AwaitingConfirmation => "#FBBF24",
        AgentState.Failed or AgentState.Unverified => "#FB7185",
        AgentState.Completed => "#34D399",
        AgentState.Paused or AgentState.NeedsUser => "#F59E0B",
        AgentState.Observing or AgentState.Planning or AgentState.Executing or AgentState.Verifying
            or AgentState.Preparing => "#22D3EE",
        _ => "#94A3B8",
    };

    public void SetStatus(string status) => StatusText = status;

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
    private void Stop() => _agent.Stop();

    [RelayCommand]
    private void PauseResume() => _agent.TogglePause();

    [RelayCommand]
    private void ToggleMicrophone()
    {
        IsMicrophoneActive = !IsMicrophoneActive;
        SetStatus(IsMicrophoneActive
            ? "Mikrofon-Platzhalter aktiv – Voice folgt in Phase 6"
            : "Bereit");
    }

    [RelayCommand]
    private void Hide() => HideRequested?.Invoke(this, EventArgs.Empty);

    private void OnAgentStatusChanged(object? sender, AgentRuntimeStatus status) =>
        ApplyStatus(status);

    /// <summary>
    /// Applies a runtime status to the pill. Also used by the snapshot renderer so
    /// the rendered states match what the live pill shows.
    /// </summary>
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
        IsAwaitingConfirmation = status.State == AgentState.AwaitingConfirmation;
        ConfirmationText = IsAwaitingConfirmation
            ? status.Detail ?? status.Message
            : null;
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

    private void OnAgentSettingsChanged(object? sender, EventArgs e) =>
        ProviderText = _agent.ProviderText;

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
