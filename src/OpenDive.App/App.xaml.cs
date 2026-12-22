using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenDive.Agent.Decisions;
using OpenDive.Agent.FastPath;
using OpenDive.Agent.Loop;
using OpenDive.Agent.Prompting;
using OpenDive.Agent.Providers;
using OpenDive.Agent.Secrets;
using OpenDive.Agent.Verification;
using OpenDive.App.Logging;
using OpenDive.App.Mcp;
using OpenDive.App.Services;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;
using OpenDive.Automation.Actions;
using OpenDive.Automation.Execution;
using OpenDive.Automation.Input;
using OpenDive.Automation.Safety;
using OpenDive.Core;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Mcp;
using OpenDive.Core.Voice;
using OpenDive.Voice.Audio;
using OpenDive.Voice.Capture;
using OpenDive.Voice.Interaction;
using OpenDive.Voice.Transcription;
using OpenDive.Voice.Tts;
using OpenDive.Voice.Vad;
using OpenDive.Core.Display;
using OpenDive.Core.Hotkeys;
using OpenDive.Core.Perception;
using OpenDive.Core.Settings;
using OpenDive.Overlay;
using OpenDive.Perception.Capture;
using OpenDive.Perception.Observation;
using OpenDive.Perception.UiAutomation;
using OpenDive.Platform;
using OpenDive.Platform.Display;
using OpenDive.Platform.Settings;
using OpenDive.Platform.Sessions;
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
    private AgentRuntimeService? _agentRuntime;
    private OnboardingWindow? _onboardingWindow;
    private SettingsWindow? _settingsWindow;
    private AppPaths? _paths;
    private ISettingsStore? _settingsStore;
    private AppSettings _settings = new();
    private ILogger? _logger;
    private DispatcherTimer? _overlayDemoTimer;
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

        if (TryGetArgumentValue(e.Args, "--diagnostics", out var diagnostic)
            && string.Equals(diagnostic, "observation", StringComparison.OrdinalIgnoreCase))
        {
            var outputDirectory = TryGetArgumentValue(e.Args, "--output", out var configuredOutput)
                ? configuredOutput
                : Path.Combine(Path.GetTempPath(), $"OpenDive-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}");
            var exitCode = RunObservationDiagnosticsAsync(outputDirectory).GetAwaiter().GetResult();
            Shutdown(exitCode);
            return;
        }

        if (TryGetArgumentValue(e.Args, "--diagnostics", out var voiceDiagnostic)
            && string.Equals(voiceDiagnostic, "voice", StringComparison.OrdinalIgnoreCase))
        {
            var output = TryGetArgumentValue(e.Args, "--output", out var configuredOutput)
                ? configuredOutput
                : Path.Combine(Path.GetTempPath(), "OpenDive-voice-diagnostics.txt");
            var seconds = TryGetArgumentValue(e.Args, "--seconds", out var configuredSeconds)
                && int.TryParse(configuredSeconds, out var parsedSeconds)
                    ? Math.Clamp(parsedSeconds, 1, 60)
                    : 5;
            Shutdown(RunVoiceDiagnostics(output, TimeSpan.FromSeconds(seconds)));
            return;
        }

        if (TryGetArgumentValue(e.Args, "--snapshot", out var snapshot)
            && string.Equals(snapshot, "overlay", StringComparison.OrdinalIgnoreCase))
        {
            var outputDirectory = TryGetArgumentValue(e.Args, "--output", out var configuredOutput)
                ? configuredOutput
                : Path.Combine(Path.GetTempPath(), "OpenDive-overlay-snapshots");
            Shutdown(RunOverlaySnapshots(outputDirectory));
            return;
        }

        if (TryGetArgumentValue(e.Args, "--snapshot", out var pillSnapshot)
            && string.Equals(pillSnapshot, "pill", StringComparison.OrdinalIgnoreCase))
        {
            var outputDirectory = TryGetArgumentValue(e.Args, "--output", out var configuredOutput)
                ? configuredOutput
                : Path.Combine(Path.GetTempPath(), "OpenDive-pill-snapshots");
            var pill = _services!.GetRequiredService<PillWindow>();
            var files = PillSnapshotRenderer.Render(pill, outputDirectory);
            _logger?.LogInformation(
                "Pill snapshots written to {OutputDirectory}: {Files}",
                outputDirectory,
                string.Join(", ", files));
            Shutdown(0);
            return;
        }

        if (TryGetArgumentValue(e.Args, "--snapshot", out var settingsSnapshot)
            && string.Equals(settingsSnapshot, "settings", StringComparison.OrdinalIgnoreCase))
        {
            var outputDirectory = TryGetArgumentValue(e.Args, "--output", out var configuredOutput)
                ? configuredOutput
                : Path.Combine(Path.GetTempPath(), "OpenDive-settings-snapshots");
            var settingsWindow = new SettingsWindow(
                _paths!,
                _settings,
                _services!.GetRequiredService<ISettingsStore>(),
                _services!.GetRequiredService<ISecretStore>(),
                _services!.GetRequiredService<ProviderFactory>(),
                _services!.GetRequiredService<ISpeechSynthesizer>(),
                _services!.GetRequiredService<ModelDownloadService>(),
                _services!.GetRequiredService<SessionHistoryStore>());
            var files = SettingsSnapshotRenderer.Render(settingsWindow, outputDirectory);
            _logger?.LogInformation(
                "Settings snapshots written to {OutputDirectory}: {Files}",
                outputDirectory,
                string.Join(", ", files));
            settingsWindow.Close();
            Shutdown(0);
            return;
        }

        if (HasArgument(e.Args, "--overlay-demo"))
        {
            RunOverlayDemo();
            return;
        }

        if (HasArgument(e.Args, "--mcp")
            || (_settings.General.EnableMcpServer && Console.IsInputRedirected))
        {
            StartMcpServer();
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

        if (HasArgument(e.Args, "--testbench"))
        {
            var testbench = _services!.GetRequiredService<TestbenchWindow>();
            MainWindow = testbench;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            testbench.Show();
            return;
        }

        _singleInstance.ActivationRequested += OnActivationRequested;
        StartShell();
        _agentRuntime = _services!.GetRequiredService<AgentRuntimeService>();
        _agentRuntime.UpdateSettings(_settings);
        _services!.GetRequiredService<VoiceRuntimeService>().UpdateSettings(_settings);

        if (HasArgument(e.Args, "--show-pill"))
        {
            ShowPill(activate: false);
        }

        if (HasArgument(e.Args, "--show-settings"))
        {
            ShowSettings();
        }

        if (!_settings.General.HasCompletedOnboarding || HasArgument(e.Args, "--onboarding"))
        {
            ShowOnboarding();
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
        services.AddSingleton<FrameBroker>();
        services.AddSingleton<IScreenCaptureService, DxgiScreenCaptureService>();
        services.AddSingleton<IUiAutomationService, FlaUiAutomationService>();
        services.AddSingleton<ITargetValidator, UiAutomationTargetValidator>();
        services.AddSingleton<FrameImageEncoder>();
        services.AddSingleton<IObservationService, ObservationService>();
        services.AddSingleton<ObservationStream>();
        services.AddSingleton<OverlayLayoutEngine>();
        services.AddSingleton<OverlaySceneBuilder>();
        services.AddSingleton<OverlayService>();
        services.AddSingleton(sp => new GuideOverlayController(sp.GetRequiredService<OverlayService>()));
        services.AddSingleton<OverlayActionObserver>();
        services.AddSingleton<IActionObserver>(sp => sp.GetRequiredService<OverlayActionObserver>());
        services.AddSingleton<OverlaySnapshotRenderer>();
        services.AddSingleton<ActionRiskClassifier>();
        services.AddSingleton<ISafetyPolicy, DefaultSafetyPolicy>();
        services.AddSingleton<IInputBackend, SendInputBackend>();
        services.AddSingleton<WpfConfirmationService>();
        services.AddSingleton<PillConfirmationService>();
        services.AddSingleton(sp => new ObservableConfirmationService(
            sp.GetRequiredService<PillConfirmationService>()));
        services.AddSingleton<IConfirmationService>(sp => sp.GetRequiredService<ObservableConfirmationService>());
        services.AddSingleton<UserInputMonitor>();
        services.AddSingleton<ExecutionController>();
        services.AddSingleton<IExecutionControl>(sp => sp.GetRequiredService<ExecutionController>());
        services.AddSingleton<IActionExecutor, ActionSequenceExecutor>();

        services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromMinutes(5) });
        services.AddSingleton<DpapiSecretStore>();
        services.AddSingleton<ISecretStore>(sp => sp.GetRequiredService<DpapiSecretStore>());
        services.AddSingleton<IProcessRunner, SystemProcessRunner>();
        services.AddSingleton<ProviderFactory>();
        services.AddSingleton<AgentDecisionParser>();
        services.AddSingleton<UiContextFormatter>();
        services.AddSingleton<AgentPromptBuilder>();
        services.AddSingleton<IOutcomeVerifier, OutcomeVerifier>();
        services.AddSingleton<FastCommandParser>();
        services.AddSingleton<AppCatalog>();
        services.AddSingleton<IProcessLauncher, ShellProcessLauncher>();
        services.AddSingleton<IFastCommandHandler, FastCommandHandler>();
        services.AddSingleton<IAgentObservationSource, AgentObservationSource>();
        services.AddSingleton<AgentRuntimeService>();
        services.AddSingleton<SessionHistoryStore>();
        services.AddSingleton<ModelDownloadService>();
        services.AddSingleton<McpToolHandler>();
        services.AddSingleton<ISpeechSynthesizer, WindowsSapiSpeechSynthesizer>();
        services.AddSingleton(sp => new BargeInController(
            sp.GetRequiredService<IExecutionControl>(),
            sp.GetRequiredService<ISpeechSynthesizer>()));
        services.AddSingleton<VoiceRuntimeService>();

        services.AddTransient<TestbenchWindow>();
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
        TrayFlyoutWindow? flyout = null;
        _trayIcon = new TrayIconService(
            () => ShowPill(activate: true),
            () =>
            {
                flyout ??= new TrayFlyoutWindow(
                    _services!.GetRequiredService<PillViewModel>(),
                    () => ShowPill(activate: true),
                    ShowSettings,
                    RequestShutdown);
                flyout.ShowNearTray();
            });
        _trayIcon.Initialize();

        _pillWindow = _services!.GetRequiredService<PillWindow>();
        _pillWindow.PositionChanged += OnPillPositionChanged;
        _pillPositioner = _services!.GetRequiredService<PillPositioner>();
        _services!.GetRequiredService<PillConfirmationService>().Attach(
            _services!.GetRequiredService<PillViewModel>(),
            _pillWindow);

        var gestureText = _settings.General.TogglePillHotkey;
        if (!HotkeyGesture.TryParse(gestureText, out var gesture))
        {
            gesture = new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt, "D");
            _logger?.LogWarning(
                "Configured hotkey '{Hotkey}' is invalid; falling back to {Fallback}.",
                gestureText,
                gesture);
        }

        try
        {
            _hotkeyService = new GlobalHotkeyService(gesture);
            _hotkeyService.Pressed += (_, _) => TogglePill();
            _logger?.LogInformation("Global hotkey {Hotkey} registered.", gesture);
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

    private int RunOverlaySnapshots(string outputDirectory)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var services = _services!;
            var monitors = services.GetRequiredService<IMonitorService>().GetMonitors();
            var primary = monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors.FirstOrDefault();
            if (primary is null)
            {
                return 2;
            }

            var renderer = services.GetRequiredService<OverlaySnapshotRenderer>();
            var builder = services.GetRequiredService<OverlaySceneBuilder>();
            var dryRun = OverlayDemoScenarios.CreateSequence(primary, CompanionMode.DryRun);
            var guide = OverlayDemoScenarios.CreateSequence(primary, CompanionMode.Guide);
            var action = OverlayDemoScenarios.CreateSequence(primary, CompanionMode.Drive);

            renderer.Render(
                builder.BuildDryRunPreview(dryRun, 1, monitors),
                primary,
                Path.Combine(outputDirectory, "overlay-dryrun.png"));
            renderer.Render(
                builder.BuildGuideStep(guide, 1, monitors),
                primary,
                Path.Combine(outputDirectory, "overlay-guide.png"));
            renderer.Render(
                builder.BuildActionStatus(
                    action,
                    1,
                    target: null,
                    "Ziel wird angefahren",
                    monitors,
                    showRipple: true),
                primary,
                Path.Combine(outputDirectory, "overlay-action.png"));

            _logger?.LogInformation("Overlay snapshots written to {OutputDirectory}.", outputDirectory);
            return 0;
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Overlay snapshot rendering failed.");
            return 1;
        }
    }

    private void RunOverlayDemo()
    {
        var services = _services!;
        var monitors = services.GetRequiredService<IMonitorService>().GetMonitors();
        if (monitors.Count == 0)
        {
            Shutdown(2);
            return;
        }

        var overlay = services.GetRequiredService<OverlayService>();
        var scenes = new[]
        {
            OverlayDemoScenarios.CreateDryRunScene(monitors, 1),
            OverlayDemoScenarios.CreateGuideScene(monitors, 1),
        };
        var index = 0;
        overlay.Show(scenes[0]);
        _overlayDemoTimer = new DispatcherTimer(
            TimeSpan.FromSeconds(3),
            DispatcherPriority.Background,
            (_, _) =>
            {
                index++;
                if (index >= scenes.Length)
                {
                    _overlayDemoTimer?.Stop();
                    _overlayDemoTimer = null;
                    overlay.Hide();
                    Shutdown(0);
                    return;
                }

                overlay.Show(scenes[index]);
            },
            Dispatcher);
        _overlayDemoTimer.Start();
    }

    private int RunVoiceDiagnostics(string outputPath, TimeSpan duration)
    {
        var lines = new List<string> { $"Voice-Diagnose ({DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss})" };
        try
        {
            var models = _paths!.ModelsDirectory;
            if (!WasapiAudioCapture.TryCreate(out var capture, out var error) || capture is null)
            {
                lines.Add($"FEHLER: {error}");
                return WriteVoiceReport(outputPath, lines, 2);
            }

            using (capture)
            {
                using var detector = VoiceActivityDetectorFactory.Create(
                    TranscriberFactory.Resolve(models, _settings.Voice.SileroVadModel));
                var segmenter = new VadSegmenter(detector);
                var utterances = new List<VoiceUtterance>();
                var windows = new List<float>();
                var gate = new object();
                var frames = 0;
                var starts = 0;
                var maxRms = 0f;
                segmenter.SpeechStarted += (_, _) => Interlocked.Increment(ref starts);
                segmenter.UtteranceCompleted += (_, utterance) =>
                {
                    lock (gate)
                    {
                        utterances.Add(utterance);
                    }
                };
                capture.FrameAvailable += (_, samples) =>
                {
                    var level = AudioLevelMeter.Measure(samples.Span);
                    lock (gate)
                    {
                        frames++;
                        maxRms = Math.Max(maxRms, level.Rms);
                        windows.AddRange(samples.ToArray());
                        while (windows.Count >= segmenter.WindowSize)
                        {
                            var chunk = windows.GetRange(0, segmenter.WindowSize).ToArray();
                            windows.RemoveRange(0, segmenter.WindowSize);
                            segmenter.Process(chunk);
                        }
                    }
                };
                capture.StartAsync().GetAwaiter().GetResult();
                Thread.Sleep(duration);
                capture.StopAsync().GetAwaiter().GetResult();
                segmenter.Flush();

                lock (gate)
                {
                    lines.Add($"VAD: {detector.Name} ({detector.WindowSize} Samples/Window)");
                    lines.Add($"Dauer: {duration.TotalSeconds:0.0}s");
                    lines.Add($"Frames: {frames}");
                    lines.Add($"Max RMS: {maxRms:0.0000} ({20 * Math.Log10(Math.Max(maxRms, 1e-6)):0.0} dBFS)");
                    lines.Add($"Speech-Starts: {starts}");
                    lines.Add($"Utterances: {utterances.Count} ({utterances.Sum(item => item.Duration.TotalSeconds):0.0}s gesamt)");
                }
            }

            return WriteVoiceReport(outputPath, lines, 0);
        }
        catch (Exception exception)
        {
            lines.Add($"FEHLER: {exception.GetType().Name}: {exception.Message}");
            return WriteVoiceReport(outputPath, lines, 1);
        }
    }

    private static int WriteVoiceReport(string outputPath, List<string> lines, int exitCode)
    {
        var fullPath = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllLines(fullPath, lines);
        return exitCode;
    }

    private async Task<int> RunObservationDiagnosticsAsync(string outputDirectory)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var observationService = _services!.GetRequiredService<IObservationService>();
            var observation = await observationService.CaptureAsync(new ObservationOptions
            {
                IncludeAllMonitors = true,
                MaxImageDimension = 0,
                ImageFormat = ObservationImageFormat.Png,
                Ui = new UiCaptureOptions
                {
                    MaxNodes = 800,
                    MaxDepth = 24,
                    Timeout = TimeSpan.FromSeconds(3),
                },
            }).ConfigureAwait(false);

            var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
            var payload = new
            {
                observation.CapturedAt,
                observation.Cursor,
                observation.IsDegraded,
                observation.Warnings,
                Ui = new
                {
                    observation.Ui.WindowTitle,
                    observation.Ui.ProcessId,
                    observation.Ui.ProcessName,
                    observation.Ui.ForegroundWindowHandle,
                    observation.Ui.Truncated,
                    observation.Ui.TimedOut,
                    observation.Ui.HadErrors,
                    ElapsedMs = observation.Ui.Elapsed.TotalMilliseconds,
                    observation.Ui.Elements,
                },
                Monitors = observation.Monitors.Select(monitor => new
                {
                    monitor.Monitor.DeviceName,
                    monitor.Monitor.Bounds,
                    monitor.Monitor.WorkArea,
                    monitor.Monitor.Dpi,
                    monitor.Monitor.IsPrimary,
                    Image = new
                    {
                        monitor.Image.MediaType,
                        monitor.Image.Width,
                        monitor.Image.Height,
                        Bytes = monitor.Image.Data.Length,
                    },
                    monitor.DirtyRects,
                }),
            };

            await File.WriteAllTextAsync(
                Path.Combine(outputDirectory, "observation.json"),
                JsonSerializer.Serialize(payload, jsonOptions)).ConfigureAwait(false);
            await File.WriteAllTextAsync(
                Path.Combine(outputDirectory, "uia.json"),
                JsonSerializer.Serialize(observation.Ui, jsonOptions)).ConfigureAwait(false);
            await File.WriteAllTextAsync(
                Path.Combine(outputDirectory, "uia.txt"),
                UiTreeTextFormatter.Format(observation.Ui)).ConfigureAwait(false);

            for (var index = 0; index < observation.Monitors.Count; index++)
            {
                var monitor = observation.Monitors[index];
                var extension = monitor.Image.MediaType == "image/png" ? "png" : "jpg";
                var fileName = $"monitor-{index}-{SanitizeFileName(monitor.Monitor.DeviceName)}.{extension}";
                await File.WriteAllBytesAsync(
                    Path.Combine(outputDirectory, fileName),
                    monitor.Image.Data).ConfigureAwait(false);
            }

            _logger?.LogInformation(
                "Observation diagnostics written to {OutputDirectory}: {MonitorCount} monitor(s), {ElementCount} UI element(s).",
                outputDirectory,
                observation.Monitors.Count,
                observation.Ui.Elements.Count);

            return observation.Monitors.Count > 0 ? 0 : 2;
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Observation diagnostics failed.");
            return 1;
        }
    }

    private static string SanitizeFileName(string value) =>
        string.Concat(value.Select(character => char.IsLetterOrDigit(character) || character is '.' or '-' or '_'
            ? character
            : '_'));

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

        _settingsWindow = new SettingsWindow(
            _paths,
            _settings,
            _services!.GetRequiredService<ISettingsStore>(),
            _services!.GetRequiredService<ISecretStore>(),
            _services!.GetRequiredService<ProviderFactory>(),
            _services!.GetRequiredService<ISpeechSynthesizer>(),
            _services!.GetRequiredService<ModelDownloadService>(),
            _services!.GetRequiredService<SessionHistoryStore>());
        _settingsWindow.SettingsSaved += (_, updated) =>
        {
            _settings = updated;
            _agentRuntime?.UpdateSettings(updated);
            _services?.GetRequiredService<VoiceRuntimeService>().UpdateSettings(updated);
        };
        _settingsWindow.OnboardingRequested += (_, _) => ShowOnboarding();
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void OnActivationRequested(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => ShowPill(activate: true));

    /// <summary>
    /// Runs the stdio MCP server without tray or pill. The WPF dispatcher stays
    /// alive for confirmation dialogs; the server ends when stdin closes.
    /// </summary>
    private void StartMcpServer()
    {
        var handler = _services!.GetRequiredService<McpToolHandler>();
        var protocol = new McpProtocol(handler, "opendive", AppInfo.VersionText);
        var server = new McpStdioServer(
            protocol,
            Console.In,
            Console.Out,
            _services!.GetRequiredService<ILogger<McpStdioServer>>());
        var cancellation = new CancellationTokenSource();
        _ = server.RunAsync(cancellation.Token).ContinueWith(
            task => Dispatcher.BeginInvoke(() =>
            {
                cancellation.Dispose();
                Shutdown(task.Exception is null ? 0 : 1);
            }),
            TaskScheduler.Default);
    }

    private void ShowOnboarding()
    {
        if (_services is null)
        {
            return;
        }

        if (_onboardingWindow is not null)
        {
            _onboardingWindow.Activate();
            return;
        }

        _onboardingWindow = new OnboardingWindow(
            _services.GetRequiredService<AppPaths>(),
            _settings,
            _services.GetRequiredService<ISettingsStore>(),
            _services.GetRequiredService<ProviderFactory>(),
            _services.GetRequiredService<ModelDownloadService>());
        _onboardingWindow.Completed += (_, updated) =>
        {
            _settings = updated;
            _agentRuntime?.UpdateSettings(updated);
            _services?.GetRequiredService<VoiceRuntimeService>().UpdateSettings(updated);
        };
        _onboardingWindow.Closed += (_, _) => _onboardingWindow = null;
        _onboardingWindow.Show();
    }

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
        _agentRuntime?.Dispose();
        _agentRuntime = null;
        _trayIcon?.Dispose();        _trayIcon = null;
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

    private static bool TryGetArgumentValue(
        IReadOnlyList<string> arguments,
        string name,
        [NotNullWhen(true)] out string? value)
    {
        for (var index = 0; index < arguments.Count - 1; index++)
        {
            if (!string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var candidate = arguments[index + 1];
            if (!candidate.StartsWith("--", StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = null;
        return false;
    }
}
