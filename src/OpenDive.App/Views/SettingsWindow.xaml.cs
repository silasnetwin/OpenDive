using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenDive.App.ViewModels;
using OpenDive.Core.Settings;
using OpenDive.Platform;

namespace OpenDive.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsWindowViewModel _viewModel;

    public SettingsWindow(AppPaths paths, AppSettings settings)
    {
        InitializeComponent();
        _viewModel = new SettingsWindowViewModel(paths, settings);
        DataContext = _viewModel;
        Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/opendive.ico", UriKind.Absolute));
    }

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

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
