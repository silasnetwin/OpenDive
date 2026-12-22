using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.UiAutomation;

/// <summary>
/// Serializes all UIA calls onto one MTA worker. UIA calls into other processes can
/// block, so callers get a deadline and the traversal stops between nodes.
/// </summary>
public sealed partial class FlaUiAutomationService : IUiAutomationService
{
    private readonly BlockingCollection<IWorkItem> _queue = new();
    private readonly Dictionary<string, AutomationElement> _lastElements = new(StringComparer.Ordinal);
    private readonly Thread _workerThread;
    private readonly ILogger<FlaUiAutomationService> _logger;
    private bool _disposed;

    public FlaUiAutomationService(ILogger<FlaUiAutomationService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _workerThread = new Thread(WorkerMain)
        {
            IsBackground = true,
            Name = "OpenDive.UI Automation",
        };
        _workerThread.SetApartmentState(ApartmentState.MTA);
        _workerThread.Start();
    }

    public Task<UiTreeSnapshot> CaptureAsync(
        UiCaptureOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return InvokeAsync(
            automation => CaptureCore(automation, options, cancellationToken),
            cancellationToken);
    }

    public Task<UiActionResult> PerformAsync(
        UiActionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return InvokeAsync(automation => PerformCore(automation, request), cancellationToken);
    }

    private UiActionResult PerformCore(UIA3Automation automation, UiActionRequest request)
    {
        _ = automation;
        if (!_lastElements.TryGetValue(request.RuntimeId, out var element))
        {
            return new UiActionResult(false, "Target is not part of the latest UI snapshot.");
        }

        try
        {
            switch (request.Kind)
            {
                case UiActionKind.Focus:
                    element.Focus();
                    break;
                case UiActionKind.Invoke:
                    var invoke = element.Patterns.Invoke.PatternOrDefault
                        ?? throw new InvalidOperationException("The target does not support Invoke.");
                    invoke.Invoke();
                    break;
                case UiActionKind.SetValue:
                    var value = element.Patterns.Value.PatternOrDefault
                        ?? throw new InvalidOperationException("The target does not support Value.");
                    value.SetValue(request.Value ?? string.Empty);
                    break;
                case UiActionKind.Toggle:
                    var toggle = element.Patterns.Toggle.PatternOrDefault
                        ?? throw new InvalidOperationException("The target does not support Toggle.");
                    toggle.Toggle();
                    break;
                case UiActionKind.Select:
                    var selection = element.Patterns.SelectionItem.PatternOrDefault
                        ?? throw new InvalidOperationException("The target does not support SelectionItem.");
                    selection.Select();
                    break;
                default:
                    return new UiActionResult(false, $"Unsupported UI action '{request.Kind}'.");
            }

            return new UiActionResult(true, $"UI action '{request.Kind}' completed.");
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "UI action {Action} failed.", request.Kind);
            return new UiActionResult(false, exception.Message);
        }
    }

    private UiTreeSnapshot CaptureCore(
        UIA3Automation automation,
        UiCaptureOptions options,
        CancellationToken cancellationToken)
    {
        _lastElements.Clear();
        var stopwatch = Stopwatch.StartNew();
        var elements = new List<UiElementSnapshot>();
        var truncated = false;
        var timedOut = false;
        var hadErrors = false;
        var foregroundWindow = GetForegroundWindow();
        var rootWindow = options.WindowHandle is > 0
            ? new IntPtr(options.WindowHandle.Value)
            : options.ForegroundWindowOnly
                ? ResolveObservationWindow(foregroundWindow)
                : IntPtr.Zero;
        string? windowTitle = null;
        var rootProcessId = 0;
        string? processName = null;

        AutomationElement root;
        try
        {
            root = rootWindow != IntPtr.Zero
                ? automation.FromHandle(rootWindow)
                : automation.GetDesktop();
            windowTitle = root.Name;
            rootProcessId = root.FrameworkAutomationElement.ProcessId.ValueOrDefault;
            processName = TryGetProcessName(rootProcessId);
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Could not open the UIA root element.");
            return new UiTreeSnapshot(
                DateTimeOffset.UtcNow,
                null,
                0,
                null,
                foregroundWindow.ToInt64(),
                rootWindow.ToInt64(),
                [],
                Truncated: false,
                TimedOut: false,
                HadErrors: true,
                stopwatch.Elapsed);
        }

        var walker = automation.TreeWalkerFactory.GetControlViewWalker();
        var nextId = 0;

        void Visit(AutomationElement element, string? parentId, int depth)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (elements.Count >= options.MaxNodes)
            {
                truncated = true;
                return;
            }

            if (depth > options.MaxDepth)
            {
                truncated = true;
                return;
            }

            if (stopwatch.Elapsed >= options.Timeout)
            {
                timedOut = true;
                return;
            }

            var elementId = parentId;
            try
            {
                if (element.IsOffscreen)
                {
                    return;
                }

                var bounds = ToScreenRect(element.BoundingRectangle);
                if (bounds.Width > 0 && bounds.Height > 0)
                {
                    elementId = $"e{nextId++:D4}";
                    var frameworkElement = element.FrameworkAutomationElement;
                    var isPassword = frameworkElement.IsPassword.ValueOrDefault;
                    var runtimeId = FormatRuntimeId(frameworkElement.RuntimeId.ValueOrDefault);
                    if (runtimeId is not null)
                    {
                        _lastElements[runtimeId] = element;
                    }

                    elements.Add(new UiElementSnapshot(
                        elementId,
                        parentId,
                        depth,
                        element.ControlType.ToString(),
                        Truncate(element.Name, options.MaxNameLength),
                        Truncate(element.AutomationId, options.MaxNameLength),
                        bounds,
                        element.IsEnabled,
                        IsOffscreen: false,
                        isPassword,
                        isPassword ? null : TryGetValue(element, options.MaxValueLength),
                        TryGetPatterns(element),
                        frameworkElement.ProcessId.ValueOrDefault,
                        frameworkElement.NativeWindowHandle.ValueOrDefault.ToInt64(),
                        runtimeId));
                }
            }
            catch (Exception exception)
            {
                hadErrors = true;
                _logger.LogTrace(exception, "UIA element could not be read.");
            }

            AutomationElement? child;
            try
            {
                child = walker.GetFirstChild(element);
            }
            catch (Exception exception)
            {
                hadErrors = true;
                _logger.LogTrace(exception, "UIA children could not be enumerated.");
                return;
            }

            while (child is not null)
            {
                Visit(child, elementId, depth + 1);
                if (truncated || timedOut || cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    child = walker.GetNextSibling(child);
                }
                catch (Exception exception)
                {
                    hadErrors = true;
                    _logger.LogTrace(exception, "UIA sibling could not be enumerated.");
                    return;
                }
            }
        }

        Visit(root, parentId: null, depth: 0);
        return new UiTreeSnapshot(
            DateTimeOffset.UtcNow,
            windowTitle,
            rootProcessId,
            processName,
            foregroundWindow.ToInt64(),
            rootWindow.ToInt64(),
            elements,
            truncated,
            timedOut,
            hadErrors,
            stopwatch.Elapsed);
    }

    private static string? TryGetValue(AutomationElement element, int maxLength)
    {
        try
        {
            var valuePattern = element.Patterns.Value.PatternOrDefault;
            return Truncate(valuePattern?.Value.Value, maxLength);
        }
        catch
        {
            return null;
        }
    }

    private static IReadOnlyList<string> TryGetPatterns(AutomationElement element)
    {
        try
        {
            return element.GetSupportedPatterns()
                .Select(pattern => pattern.ToString() ?? pattern.GetType().Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .Take(32)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static string? FormatRuntimeId(int[]? runtimeId) =>
        runtimeId is { Length: > 0 } ? string.Join('.', runtimeId) : null;

    private static string? TryGetProcessName(int processId)
    {
        try
        {
            return Process.GetProcessById(processId).ProcessName;
        }
        catch
        {
            return null;
        }
    }

    private static ScreenRect ToScreenRect(System.Drawing.Rectangle rectangle) =>
        new(rectangle.X, rectangle.Y, Math.Max(0, rectangle.Width), Math.Max(0, rectangle.Height));

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return value;
        }

        return value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength), "…");
    }

    private Task<T> InvokeAsync<T>(Func<UIA3Automation, T> work, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _queue.Add(new WorkItem<T>(work, completion, cancellationToken));
        }
        catch (InvalidOperationException)
        {
            throw new ObjectDisposedException(nameof(FlaUiAutomationService));
        }

        return completion.Task.WaitAsync(cancellationToken);
    }

    private void WorkerMain()
    {
        UIA3Automation? automation = null;
        try
        {
            automation = new UIA3Automation();
            foreach (var workItem in _queue.GetConsumingEnumerable())
            {
                workItem.Run(automation);
            }
        }
        catch (Exception exception)
        {
            _logger.LogCritical(exception, "UI Automation worker stopped.");
            _queue.CompleteAdding();
            while (_queue.TryTake(out var pending))
            {
                pending.Fail(exception);
            }
        }
        finally
        {
            automation?.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.CompleteAdding();
        if (_workerThread.Join(TimeSpan.FromSeconds(2)))
        {
            _queue.Dispose();
        }
        else
        {
            _logger.LogWarning("UI Automation worker did not stop within the shutdown timeout.");
        }
    }

    private interface IWorkItem
    {
        void Run(UIA3Automation automation);

        void Fail(Exception exception);
    }

    private sealed class WorkItem<T> : IWorkItem
    {
        private readonly Func<UIA3Automation, T> _work;
        private readonly TaskCompletionSource<T> _completion;
        private readonly CancellationToken _cancellationToken;

        public WorkItem(
            Func<UIA3Automation, T> work,
            TaskCompletionSource<T> completion,
            CancellationToken cancellationToken)
        {
            _work = work;
            _completion = completion;
            _cancellationToken = cancellationToken;
        }

        public void Run(UIA3Automation automation)
        {
            if (_cancellationToken.IsCancellationRequested)
            {
                _completion.TrySetCanceled(_cancellationToken);
                return;
            }

            try
            {
                _completion.TrySetResult(_work(automation));
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                _completion.TrySetCanceled(_cancellationToken);
            }
            catch (Exception exception)
            {
                _completion.TrySetException(exception);
            }
        }

        public void Fail(Exception exception) => _completion.TrySetException(exception);
    }

    /// <summary>
    /// The pill is focused while the user types a goal, so the foreground window is
    /// often OpenDive itself. In that case observe the topmost other application
    /// instead of the agent's own HUD.
    /// </summary>
    private static IntPtr ResolveObservationWindow(IntPtr foreground)
    {
        if (foreground == IntPtr.Zero || !BelongsToCurrentProcess(foreground))
        {
            return foreground;
        }

        var candidate = GetTopWindow(IntPtr.Zero);
        while (candidate != IntPtr.Zero)
        {
            if (candidate != foreground
                && IsWindowVisible(candidate)
                && GetWindowTextLength(candidate) > 0
                && !BelongsToCurrentProcess(candidate)
                && (GetWindowLong(candidate, GwlExStyle) & WsExToolWindow) == 0)
            {
                return candidate;
            }

            candidate = GetWindow(candidate, GwHwndNext);
        }

        return foreground;
    }

    private static bool BelongsToCurrentProcess(IntPtr window)
    {
        _ = GetWindowThreadProcessId(window, out var processId);
        return processId == (uint)Environment.ProcessId;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetTopWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr window, uint command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    private static partial int GetWindowTextLength(IntPtr window);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    private const uint GwHwndNext = 2;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
}
