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

    private UiTreeSnapshot CaptureCore(
        UIA3Automation automation,
        UiCaptureOptions options,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var elements = new List<UiElementSnapshot>();
        var truncated = false;
        var timedOut = false;
        var hadErrors = false;
        var foregroundWindow = GetForegroundWindow();
        string? windowTitle = null;
        var rootProcessId = 0;
        string? processName = null;

        AutomationElement root;
        try
        {
            root = options.ForegroundWindowOnly && foregroundWindow != IntPtr.Zero
                ? automation.FromHandle(foregroundWindow)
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
                        FormatRuntimeId(frameworkElement.RuntimeId.ValueOrDefault)));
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

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();
}
