using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenDive.Agent.Providers;
using OpenDive.App.Services;
using OpenDive.App.ViewModels;
using OpenDive.Core.Agent;
using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;
using OpenDive.Platform.Sessions;

namespace OpenDive.App.Views;

public partial class SettingsWindow : Window
{
    private const string ProjectUrl = "https://github.com/silasnetwin/OpenDive";
    private readonly SettingsWindowViewModel _viewModel;

    public SettingsWindow(
        AppPaths paths,
        AppSettings settings,
        ISettingsStore settingsStore,
        ISecretStore secretStore,
        ProviderFactory providerFactory,
        ISpeechSynthesizer synthesizer,
        ModelDownloadService downloader,
        SessionHistoryStore history)
    {
        InitializeComponent();
        _viewModel = new SettingsWindowViewModel(
            paths,
            settings,
            settingsStore,
            secretStore,
            providerFactory,
            synthesizer,
            downloader,
            history);
        _viewModel.Saved += (_, updated) => SettingsSaved?.Invoke(this, updated);
        DataContext = _viewModel;
        Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute));
        Loaded += async (_, _) => await _viewModel.InitializeAsync();
    }

    public event EventHandler<AppSettings>? SettingsSaved;

    public event EventHandler? OnboardingRequested;

    private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
    {
        if (!Directory.Exists(_viewModel.Paths.RootDirectory))
        {
            Directory.CreateDirectory(_viewModel.Paths.RootDirectory);
        }

        OpenInShell(_viewModel.Paths.RootDirectory);
    }

    private void OnOpenDocsClick(object sender, RoutedEventArgs e) => OpenInShell(ProjectUrl);

    private void OnRestartOnboardingClick(object sender, RoutedEventArgs e)
    {
        OnboardingRequested?.Invoke(this, EventArgs.Empty);
        Close();
    }

    private async void OnSaveApiKeyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.SaveApiKeyAsync(ApiKeyBox.Password);
            ApiKeyBox.Clear();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"API-Key konnte nicht gespeichert werden: {exception.Message}",
                "OpenDive",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static void OpenInShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Opening a link is best effort; the window stays usable.
        }
    }
}
