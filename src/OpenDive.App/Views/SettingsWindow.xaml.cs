using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenDive.Agent.Providers;
using OpenDive.App.ViewModels;
using OpenDive.Core.Agent;
using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;

namespace OpenDive.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsWindowViewModel _viewModel;

    public SettingsWindow(
        AppPaths paths,
        AppSettings settings,
        ISettingsStore settingsStore,
        ISecretStore secretStore,
        ProviderFactory providerFactory,
        ISpeechSynthesizer synthesizer)
    {
        InitializeComponent();
        _viewModel = new SettingsWindowViewModel(
            paths,
            settings,
            settingsStore,
            secretStore,
            providerFactory,
            synthesizer);
        _viewModel.Saved += (_, updated) => SettingsSaved?.Invoke(this, updated);
        DataContext = _viewModel;
        Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute));
        Loaded += async (_, _) => await _viewModel.RefreshSecretStatusAsync();
    }

    public event EventHandler<AppSettings>? SettingsSaved;

    private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
    {
        if (!Directory.Exists(_viewModel.Paths.RootDirectory))
        {
            Directory.CreateDirectory(_viewModel.Paths.RootDirectory);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = _viewModel.Paths.RootDirectory,
            UseShellExecute = true,
        });
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.SaveAsync();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"Einstellungen konnten nicht gespeichert werden: {exception.Message}",
                "OpenDive",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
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

    private async void OnDeleteApiKeyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.DeleteApiKeyAsync();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"API-Key konnte nicht gelöscht werden: {exception.Message}",
                "OpenDive",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnDiscoverModelsClick(object sender, RoutedEventArgs e) =>
        await _viewModel.DiscoverOllamaModelsAsync();

    private async void OnTestSpeechClick(object sender, RoutedEventArgs e) =>
        await _viewModel.TestSpeechAsync();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
