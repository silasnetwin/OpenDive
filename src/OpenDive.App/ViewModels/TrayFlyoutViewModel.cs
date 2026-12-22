using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenDive.Core;

namespace OpenDive.App.ViewModels;

/// <summary>Backing model for the liquid-glass tray flyout.</summary>
public sealed partial class TrayFlyoutViewModel : ObservableObject
{
    private readonly PillViewModel _pill;

    public TrayFlyoutViewModel(PillViewModel pill)
    {
        _pill = pill ?? throw new ArgumentNullException(nameof(pill));
        _pill.PropertyChanged += (_, _) => Refresh();
    }

    public event EventHandler? OpenPillRequested;

    public event EventHandler? SettingsRequested;

    public event EventHandler? ExitRequested;

    public string VersionText => $"v{AppInfo.VersionText}";

    public string ProviderText => _pill.ProviderText;

    public string StateText => _pill.StateText;

    public string StatusText => _pill.StatusText;

    public string StatusAccent => _pill.StatusAccent;

    public bool IsRunning => _pill.IsRunning;

    public IReadOnlyList<PillModeOption> Modes => _pill.Modes;

    [RelayCommand]
    private void SelectMode(PillModeOption? option)
    {
        if (option is null)
        {
            return;
        }

        _pill.SelectModeCommand.Execute(option);
        Refresh();
    }

    [RelayCommand]
    private void OpenPill() => OpenPillRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    private void Refresh()
    {
        OnPropertyChanged(nameof(ProviderText));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusAccent));
        OnPropertyChanged(nameof(IsRunning));
    }
}
