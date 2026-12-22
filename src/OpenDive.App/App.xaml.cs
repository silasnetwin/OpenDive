using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenDive.App.Logging;
using OpenDive.App.Services;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;
using OpenDive.Core.Display;
using OpenDive.Core.Hotkeys;
using OpenDive.Core.Settings;
using OpenDive.Platform;
using OpenDive.Platform.Display;
using OpenDive.Platform.Settings;
using OpenDive.Platform.SingleInstance;
using Serilog;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Display;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace OpenDive.App;

public partial class App : Application
{
    private const string AppId = "OpenDive";
    private ServiceProvider? _services;
    private SingleInstanceGuard? _singleInstance;
    private TrayIconService? _trayIcon;
    private GlobalHotkeyService? _hotkeyService;
    private PillWindow? _pillWindow;
    private PillPositioner? _pillPositioner;
    private SettingsWindow? _settingsWindow;
    private AppPaths? _paths;
    private ISettingsStore? _settingsStore;
    private AppSettings _settings = new();
    private ILogger? _logger;
    private bool _isShuttingDown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ConfigureServices();

        if (HasArgument(e.Args, "--self-test"))
        {
            var exitCode = AppSelfTest.RunAsync(_services!, _settings).GetAwaiter().GetResult();
            Shutdown(exitCode);
            return;
        }

        _singleInstance = SingleInstanceGuard.Create(AppId);
        if (!_singleInstance.IsPrimary)
        {
            _singleInstance.SignalExistingInstance(TimeSpan.FromSeconds(2));
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown(0);
            return;
        }

        _singleInstance.ActivationRequested += OnActivationRequested;
        StartShell();

        if (HasArgument(e.Args, "--show-pill"))
        {
            ShowPill(activate: false);
        }

        if (HasArgument(e.Args, "--show-settings"))
        {
            ShowSettings();
        }
    }

    private void ConfigureServices()
    {
        _paths = AppPaths.CreateDefault();
        _paths.EnsureDirectories();

        var serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Debug()
            .WriteTo.File(
                path: Path.Combine(_paths.LogsDirectory, "opendive-.log"),
                formatter: new RedactingTextFormatter(new MessageTemplateTextFormatter(
                    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
                    CultureInfo.InvariantCulture)),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: false)
            .CreateLogger();

        Log.Logger = serilogLogger;

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information);
            builder.AddSerilog(serilogLogger, dispose: false);
        });
        services.AddSingleton(_paths);
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IMonitorService, WindowsMonitorService>();
        services.AddSingleton<PillViewModel>();
        services.AddSingleton<PillWindow>();
        services.AddSingleton<PillPositioner>();

        _services = services.BuildServiceProvider();
        _logger = _services.GetRequiredService<ILogger<App>>();
        _settingsStore = _services.GetRequiredService<ISettingsStore>();
        _settings = _settingsStore.LoadAsync().GetAwaiter().GetResult();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void StartShell()
    {
        _trayIcon = new TrayIconService(
            () => ShowPill(activate: true),
            ShowSettings,
            RequestShutdown);
        _trayIcon.Initialize();

        _pillWindow = _services!.GetRequiredService<PillWindow>();
        _pillWindow.PositionChanged += OnPillPositionChanged;
        _pillPositioner = _services!.GetRequiredService<PillPositioner>();

        var gestureText = _settings.General.TogglePillHotkey;
        if (!HotkeyGesture.TryParse(gestureText, out var gesture))
        {
            gesture = new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Shift, "Space");
            _logger?.LogWarning(
                "Configured hotkey '{Hotkey}' is invalid; falling back to {Fallback}.",
                gestureText,
                gesture);
        }

        try
        {
            _hotkeyService = new GlobalHotkeyService(gesture);
            _hotkeyService.Pressed += (_, _) => TogglePill();
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Global hotkey could not be registered.");
            _trayIcon.SetStatus("Hotkey nicht verfügbar");
        }

        if (!_settings.General.StartMinimized)
        {
            ShowPill(activate: false);
        }
    }

    private void TogglePill()
    {
        if (_pillWindow?.IsVisible == true)
        {
            _pillWindow.Hide();
            _trayIcon?.SetStatus("bereit");
            return;
        }

        ShowPill(activate: true);
    }

    private void ShowPill(bool activate)
    {
        if (_pillWindow is null || _pillPositioner is null)
        {
            return;
        }

        _pillWindow.ShowPill();
        try
        {
            var savedPosition = _settings.Pill.HasSavedPosition
                ? new ScreenPoint(_settings.Pill.Left!.Value, _settings.Pill.Top!.Value)
                : (ScreenPoint?)null;
            _pillPositioner.Position(_pillWindow, savedPosition);
        }
        catch (Exception exception)
        {
            _logger?.LogWarning(exception, "Pill could not be positioned; using WPF default placement.");
        }

        if (activate)
        {
            _pillWindow.ActivatePill();
        }

        _trayIcon?.SetStatus("Pill geöffnet");
    }

    private void OnPillPositionChanged(object? sender, EventArgs e)
    {
        if (_pillWindow is null || _pillPositioner is null || !_pillPositioner.TryGetBounds(_pillWindow, out var bounds))
        {
            return;
        }

        _settings = _settings with
        {
            Pill = _settings.Pill with { Left = bounds.X, Top = bounds.Y },
        };
        _ = SaveSettingsAsync();
    }

    private async Task SaveSettingsAsync()
    {
        if (_settingsStore is null)
        {
            return;
        }

        try
        {
            await _settingsStore.SaveAsync(_settings).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger?.LogWarning(exception, "Settings could not be saved.");
        }
    }

    private void ShowSettings()
    {
        if (_paths is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_paths, _settings);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void OnActivationRequested(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => ShowPill(activate: true));

    private void RequestShutdown()
    {
        if (_isShuttingDown)
        {
            return;
        }

        _isShuttingDown = true;
        _pillWindow?.PrepareForShutdown();
        _settingsWindow?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _isShuttingDown = true;
        _hotkeyService?.Dispose();
        _hotkeyService = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _pillWindow?.PrepareForShutdown();
        _pillWindow?.Close();
        _pillWindow = null;
        _singleInstance?.Dispose();
        _singleInstance = null;
        _services?.Dispose();
        _services = null;
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Unhandled UI exception.");
        MessageBox.Show(
            "OpenDive hat einen unerwarteten Fehler festgestellt. Details stehen im Log.",
            "OpenDive",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        RequestShutdown();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled application exception.");
        Log.CloseAndFlush();
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Unobserved task exception.");
        e.SetObserved();
    }

    private static bool HasArgument(IEnumerable<string> arguments, string expected) =>
        arguments.Any(argument => string.Equals(argument, expected, StringComparison.OrdinalIgnoreCase));
}
