using OpenDive.Core.Automation;
using OpenDive.Core.Display;

namespace OpenDive.Overlay;

/// <summary>
/// Bridges action-observer events into overlay scenes. Dry Run shows the planned
/// sequence, Guide queues paced hints, Drive/Background show live target status.
/// </summary>
public sealed class OverlayActionObserver : IActionObserver
{
    private readonly OverlayService _overlay;
    private readonly OverlaySceneBuilder _sceneBuilder;
    private readonly IMonitorService _monitorService;
    private readonly GuideOverlayController _guide;
    private ActionSequence? _sequence;

    public OverlayActionObserver(
        OverlayService overlay,
        OverlaySceneBuilder sceneBuilder,
        IMonitorService monitorService,
        GuideOverlayController guide)
    {
        _overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
        _sceneBuilder = sceneBuilder ?? throw new ArgumentNullException(nameof(sceneBuilder));
        _monitorService = monitorService ?? throw new ArgumentNullException(nameof(monitorService));
        _guide = guide ?? throw new ArgumentNullException(nameof(guide));
    }

    public void OnSequenceStarted(ActionSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        _sequence = sequence;
        _guide.Cancel();
        var monitors = _monitorService.GetMonitors();
        switch (sequence.Mode)
        {
            case CompanionMode.DryRun:
                _overlay.Show(_sceneBuilder.BuildDryRunPreview(sequence, 0, monitors));
                break;
            case CompanionMode.Guide:
                break;
            default:
                _overlay.Show(_sceneBuilder.BuildActionStatus(
                    sequence,
                    0,
                    target: null,
                    $"{sequence.Mode}: Sequenz gestartet",
                    monitors));
                break;
        }
    }

    public void OnStepStarting(ActionStep step, int index)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (_sequence is null)
        {
            return;
        }

        var monitors = _monitorService.GetMonitors();
        switch (_sequence.Mode)
        {
            case CompanionMode.DryRun:
                _overlay.Show(_sceneBuilder.BuildDryRunPreview(_sequence, index, monitors));
                break;
            case CompanionMode.Guide:
                _guide.Enqueue(_sceneBuilder.BuildGuideStep(_sequence, index, monitors));
                break;
            default:
                _overlay.Show(_sceneBuilder.BuildActionStatus(
                    _sequence,
                    index,
                    target: null,
                    $"Schritt {index + 1}: {step.Description}",
                    monitors));
                break;
        }
    }

    public void OnStepCompleted(ActionStepResult result, int index)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_sequence is null)
        {
            return;
        }

        var monitors = _monitorService.GetMonitors();
        switch (_sequence.Mode)
        {
            case CompanionMode.DryRun:
                _overlay.Show(_sceneBuilder.BuildDryRunPreview(
                    _sequence,
                    Math.Min(index + 1, _sequence.Steps.Count - 1),
                    monitors));
                break;
            case CompanionMode.Guide:
                break;
            default:
                _overlay.Show(_sceneBuilder.BuildActionStatus(
                    _sequence,
                    index,
                    result.Target,
                    result.Message,
                    monitors,
                    showRipple: result.Status == ActionStepStatus.Completed));
                break;
        }
    }

    public void OnSequenceCompleted(ActionSequenceResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_sequence is null)
        {
            return;
        }

        var monitors = _monitorService.GetMonitors();
        switch (_sequence.Mode)
        {
            case CompanionMode.DryRun:
                _overlay.ShowTemporary(
                    _sceneBuilder.BuildDryRunPreview(_sequence, _sequence.Steps.Count - 1, monitors),
                    TimeSpan.FromSeconds(5));
                break;
            case CompanionMode.Guide:
                _guide.Complete();
                break;
            default:
                _overlay.ShowTemporary(
                    _sceneBuilder.BuildActionStatus(
                        _sequence,
                        Math.Max(0, _sequence.Steps.Count - 1),
                        target: null,
                        $"{result.Status}: {result.Message}",
                        monitors),
                    TimeSpan.FromSeconds(2.5));
                break;
        }

        _sequence = null;
    }
}
