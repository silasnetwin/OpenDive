using System.Windows;
using System.Windows.Media.Imaging;
using OpenDive.Agent.Providers;
using OpenDive.App.Services;
using OpenDive.App.ViewModels;
using OpenDive.Core.Settings;
using OpenDive.Platform;

namespace OpenDive.App.Views;

public partial class OnboardingWindow : Window
{
    private readonly OnboardingViewModel _viewModel;

    public OnboardingWindow(
        AppPaths paths,
        AppSettings settings,
        ISettingsStore settingsStore,
        ProviderFactory providerFactory,
        ModelDownloadService downloader)
    {
        ArgumentNullException.ThrowIfNull(paths);
        InitializeComponent();
        _viewModel = new OnboardingViewModel(settings, settingsStore, providerFactory, downloader);
        _viewModel.Completed += (_, updated) =>
        {
            Completed?.Invoke(this, updated);
            Close();
        };
        DataContext = _viewModel;
        Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute));
    }

    public event EventHandler<AppSettings>? Completed;
}
