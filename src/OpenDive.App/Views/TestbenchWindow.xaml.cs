using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using OpenDive.Automation.Actions;
using OpenDive.Automation.Execution;
using OpenDive.Automation.Input;
using OpenDive.Automation.Safety;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;
using OpenDive.Overlay;

namespace OpenDive.App.Views;

public partial class TestbenchWindow : Window
{
    private readonly IUiAutomationService _uiAutomation;
    private readonly ITargetValidator _targetValidator;
    private readonly IInputBackend _input;
    private readonly ISafetyPolicy _safety;
    private readonly IConfirmationService _confirmation;
    private readonly UserInputMonitor _inputMonitor;
    private readonly OverlayActionObserver _overlayObserver;
    private readonly ILogger<TestbenchWindow> _logger;
    private readonly ILogger<ActionSequenceExecutor> _executorLogger;
    private ExecutionController? _activeController;
    private EventHandler<UserInputEventArgs>? _userInputHandler;
    private EventHandler? _emergencyHandler;
    private DateTimeOffset _suppressPauseUntil;
    private int _counter;
    private bool _running;

    public TestbenchWindow(
        IUiAutomationService uiAutomation,
        ITargetValidator targetValidator,
        IInputBackend input,
        ISafetyPolicy safety,
        IConfirmationService confirmation,
        UserInputMonitor inputMonitor,
        OverlayActionObserver overlayObserver,
        ILogger<TestbenchWindow> logger,
        ILogger<ActionSequenceExecutor> executorLogger)
    {
        _uiAutomation = uiAutomation ?? throw new ArgumentNullException(nameof(uiAutomation));
        _targetValidator = targetValidator ?? throw new ArgumentNullException(nameof(targetValidator));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _safety = safety ?? throw new ArgumentNullException(nameof(safety));
        _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        _inputMonitor = inputMonitor ?? throw new ArgumentNullException(nameof(inputMonitor));
        _overlayObserver = overlayObserver ?? throw new ArgumentNullException(nameof(overlayObserver));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _executorLogger = executorLogger ?? throw new ArgumentNullException(nameof(executorLogger));
        InitializeComponent();
        ModeCombo.ItemsSource = Enum.GetValues<CompanionMode>();
        ModeCombo.SelectedItem = CompanionMode.Drive;
        SpeedCombo.ItemsSource = Enum.GetValues<InputSpeedProfile>();
        SpeedCombo.SelectedItem = InputSpeedProfile.Balanced;
        SetButtons();
    }

    private void OnIncrementClick(object sender, RoutedEventArgs e)
    {
        _counter++;
        CounterText.Text = _counter.ToString(CultureInfo.InvariantCulture);
        AppendLog($"Sandbox: Zähler = {_counter}");
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_running)
        {
            return;
        }

        _running = true;
        SetButtons();
        var controller = new ExecutionController();
        _activeController = controller;
        controller.Paused += (_, args) => AppendLog($"PAUSE: {args.Reason}");
        controller.Resumed += (_, _) => AppendLog("RESUME");
        controller.EmergencyStopRequested += (_, _) => AppendLog("EMERGENCY STOP");

        try
        {
            var windowHandle = new WindowInteropHelper(this).Handle;
            var tree = await _uiAutomation.CaptureAsync(new UiCaptureOptions
            {
                WindowHandle = windowHandle.ToInt64(),
                ForegroundWindowOnly = false,
                MaxNodes = 800,
                Timeout = TimeSpan.FromSeconds(2),
            });
            var textElement = tree.Elements.FirstOrDefault(
                element => string.Equals(element.AutomationId, "SandboxText", StringComparison.Ordinal));
            var buttonElement = tree.Elements.FirstOrDefault(
                element => string.Equals(element.AutomationId, "IncrementButton", StringComparison.Ordinal));
            if (textElement is null || buttonElement is null)
            {
                AppendLog("Sandbox-Elemente wurden im UIA-Baum nicht gefunden.");
                return;
            }

            var textTarget = TrackedTarget.FromElement(textElement);
            var buttonTarget = TrackedTarget.FromElement(buttonElement);
            var mode = ModeCombo.SelectedItem is CompanionMode selectedMode
                ? selectedMode
                : CompanionMode.Drive;
            var speed = SpeedCombo.SelectedItem is InputSpeedProfile selectedSpeed
                ? selectedSpeed
                : InputSpeedProfile.Balanced;
            var steps = BuildSteps(mode, textTarget, buttonTarget);
            if (ForceConfirmationCheck.IsChecked == true)
            {
                steps[^1] = steps[^1] with { RiskHint = ActionRisk.Critical };
            }

            var sequence = new ActionSequence(
                Guid.NewGuid().ToString("N"),
                "Testbench: Text setzen und Zähler erhöhen",
                mode,
                steps,
                windowHandle.ToInt64());
            AppendLog($"Starte {mode} mit {steps.Count} Schritten und Profil {speed}.");

            if (PauseOnInputCheck.IsChecked == true)
            {
                _inputMonitor.EnsureOperational();
                _userInputHandler = (_, args) =>
                {
                    if (DateTimeOffset.UtcNow < _suppressPauseUntil)
                    {
                        return;
                    }

                    _activeController?.Pause($"Nutzereingabe: {args.Kind}");
                };
                _emergencyHandler = (_, _) => _activeController?.EmergencyStop("Esc Esc");
                _inputMonitor.UserInputDetected += _userInputHandler;
                _inputMonitor.EmergencyStopRequested += _emergencyHandler;
                _inputMonitor.Arm();
            }

            var observers = new List<IActionObserver>
            {
                new DelegateActionObserver(AppendLog),
            };
            if (OverlayCheck.IsChecked == true)
            {
                observers.Add(_overlayObserver);
            }

            var executor = new ActionSequenceExecutor(
                _input,
                _uiAutomation,
                _targetValidator,
                _safety,
                _confirmation,
                controller,
                new CompositeActionObserver(
                    observers,
                    exception => AppendLog($"Observer-Fehler: {exception.Message}")),
                _executorLogger);
            var result = await executor.ExecuteAsync(
                sequence,
                new ActionExecutionContext
                {
                    Speed = speed,
                    HumanizeMovement = true,
                });
            StatusText.Text = result.Status.ToString();
            AppendLog($"Ergebnis: {result.Status} – {result.Message}");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Testbench run failed.");
            AppendLog($"FEHLER: {exception.GetType().Name}: {exception.Message}");
            StatusText.Text = "Fehler";
        }
        finally
        {
            _inputMonitor.Disarm();
            if (_userInputHandler is not null)
            {
                _inputMonitor.UserInputDetected -= _userInputHandler;
                _userInputHandler = null;
            }

            if (_emergencyHandler is not null)
            {
                _inputMonitor.EmergencyStopRequested -= _emergencyHandler;
                _emergencyHandler = null;
            }

            _activeController = null;
            controller.Dispose();
            _running = false;
            SetButtons();
        }
    }

    private static List<ActionStep> BuildSteps(
        CompanionMode mode,
        TrackedTarget textTarget,
        TrackedTarget buttonTarget)
    {
        if (mode == CompanionMode.Background)
        {
            return
            [
                new ActionStep(
                    "set-value",
                    AutomationAction.SetValue(textTarget, "Hallo Background"),
                    "Textfeld per UI Automation beschreiben",
                    ActionRisk.Medium),
                new ActionStep(
                    "invoke-counter",
                    AutomationAction.Invoke(buttonTarget),
                    "Zähler per UI Automation erhöhen",
                    ActionRisk.Medium),
            ];
        }

        return
        [
            new ActionStep(
                "focus",
                new AutomationAction
                {
                    Kind = AutomationActionKind.FocusElement,
                    Target = textTarget,
                },
                "Sandbox-Textfeld fokussieren",
                ActionRisk.Low),
            new ActionStep(
                "type",
                AutomationAction.Type("Hallo OpenDive"),
                "Text in die Sandbox tippen",
                ActionRisk.Low),
            new ActionStep(
                "invoke-counter",
                AutomationAction.Invoke(buttonTarget),
                "Zähler erhöhen",
                ActionRisk.Medium),
        ];
    }

    private void OnPauseClick(object sender, RoutedEventArgs e) =>
        _activeController?.Pause("manuell pausiert");

    private void OnResumeClick(object sender, RoutedEventArgs e)
    {
        _suppressPauseUntil = DateTimeOffset.UtcNow.AddMilliseconds(800);
        _activeController?.Resume();
    }

    private void OnStopClick(object sender, RoutedEventArgs e) =>
        _activeController?.EmergencyStop("Stopp-Button");

    private void SetButtons()
    {
        StartButton.IsEnabled = !_running;
        PauseButton.IsEnabled = _running;
        ResumeButton.IsEnabled = _running;
        StopButton.IsEnabled = _running;
    }

    private void AppendLog(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => AppendLog(message));
            return;
        }

        LogList.Items.Add($"{DateTime.Now:HH:mm:ss.fff}  {message}");
        if (LogList.Items.Count > 0)
        {
            LogList.ScrollIntoView(LogList.Items[^1]);
        }
    }

    private sealed class DelegateActionObserver : IActionObserver
    {
        private readonly Action<string> _log;

        public DelegateActionObserver(Action<string> log)
        {
            _log = log;
        }

        public void OnSequenceStarted(ActionSequence sequence) =>
            _log($"Sequenz gestartet: {sequence.Goal}");

        public void OnStepStarting(ActionStep step, int index) =>
            _log($"Schritt {index + 1}: {step.Id} – {step.Description}");

        public void OnStepCompleted(ActionStepResult result, int index) =>
            _log($"  → {result.StepId}: {result.Status} ({result.Message})");

        public void OnSequenceCompleted(ActionSequenceResult result) =>
            _log($"Sequenz beendet: {result.Status}");
    }
}
