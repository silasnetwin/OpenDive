using Microsoft.Extensions.Logging;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.Observation;

public sealed class ObservationService : IObservationService
{
    private readonly IScreenCaptureService _screenCapture;
    private readonly IUiAutomationService _uiAutomation;
    private readonly IMonitorService _monitorService;
    private readonly FrameImageEncoder _imageEncoder;
    private readonly ILogger<ObservationService> _logger;

    public ObservationService(
        IScreenCaptureService screenCapture,
        IUiAutomationService uiAutomation,
        IMonitorService monitorService,
        FrameImageEncoder imageEncoder,
        ILogger<ObservationService> logger)
    {
        _screenCapture = screenCapture ?? throw new ArgumentNullException(nameof(screenCapture));
        _uiAutomation = uiAutomation ?? throw new ArgumentNullException(nameof(uiAutomation));
        _monitorService = monitorService ?? throw new ArgumentNullException(nameof(monitorService));
        _imageEncoder = imageEncoder ?? throw new ArgumentNullException(nameof(imageEncoder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScreenObservation> CaptureAsync(
        ObservationOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var warnings = new List<string>();
        var captureTask = Task.Run(
            () => _screenCapture.Capture(new ScreenCaptureOptions(), cancellationToken),
            cancellationToken);
        var uiTask = _uiAutomation.CaptureAsync(options.Ui, cancellationToken);

        ScreenCaptureResult capture;
        try
        {
            capture = await captureTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Screen capture failed.");
            warnings.Add($"Screen capture failed: {exception.Message}");
            capture = new ScreenCaptureResult([], warnings.ToArray());
        }

        UiTreeSnapshot uiTree;
        try
        {
            uiTree = await uiTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "UI Automation failed.");
            warnings.Add($"UI Automation failed: {exception.Message}");
            uiTree = new UiTreeSnapshot(
                DateTimeOffset.UtcNow,
                null,
                0,
                null,
                0,
                0,
                [],
                Truncated: false,
                TimedOut: false,
                HadErrors: true,
                TimeSpan.Zero);
        }

        warnings.AddRange(capture.Warnings);
        if (uiTree.TimedOut)
        {
            warnings.Add("UI Automation reached its deadline and returned a partial tree.");
        }

        if (uiTree.HadErrors)
        {
            warnings.Add("Some UI Automation elements could not be read.");
        }

        var cursor = _monitorService.GetCursorPosition();
        IReadOnlyList<CapturedFrame> frames;
        if (options.IncludeAllMonitors)
        {
            frames = capture.Frames;
        }
        else
        {
            var activeFrame = SelectActiveFrame(capture.Frames, cursor);
            frames = activeFrame is null ? [] : [activeFrame];
        }

        var monitors = new List<MonitorObservation>();
        foreach (var frame in frames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var image = _imageEncoder.Encode(
                    frame,
                    options.ImageFormat,
                    options.MaxImageDimension,
                    options.JpegQuality);
                monitors.Add(new MonitorObservation(frame.Monitor, image, frame.DirtyRects));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Frame encoding failed for {Monitor}.", frame.Monitor.DeviceName);
                warnings.Add($"{frame.Monitor.DeviceName}: frame encoding failed ({exception.Message})");
            }
        }

        if (monitors.Count == 0)
        {
            warnings.Add("No monitor image could be captured.");
        }

        return new ScreenObservation(
            DateTimeOffset.UtcNow,
            uiTree,
            monitors,
            cursor,
            IsDegraded: warnings.Count > 0,
            warnings);
    }

    private static CapturedFrame? SelectActiveFrame(IReadOnlyList<CapturedFrame> frames, ScreenPoint cursor)
    {
        if (frames.Count == 0)
        {
            return null;
        }

        return frames.FirstOrDefault(frame => frame.Monitor.Bounds.Contains(cursor)) ?? frames[0];
    }
}
