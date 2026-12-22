using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace OpenDive.App.ViewModels;

public sealed partial class PillViewModel : ObservableObject
{
    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private bool _isMicrophoneActive;

    [ObservableProperty]
    private string _statusText = "Bereit";

    public event EventHandler? HideRequested;

    public event EventHandler? StopRequested;

    [RelayCommand]
    private void ToggleMicrophone()
    {
        IsMicrophoneActive = !IsMicrophoneActive;
        StatusText = IsMicrophoneActive
            ? "Mikrofon-Platzhalter aktiv – Voice folgt in Phase 6"
            : "Bereit";
    }

    [RelayCommand]
    private void Stop()
    {
        StatusText = "Kein Agent aktiv";
        StopRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Hide() => HideRequested?.Invoke(this, EventArgs.Empty);

    public void SetStatus(string status) => StatusText = status;
}
