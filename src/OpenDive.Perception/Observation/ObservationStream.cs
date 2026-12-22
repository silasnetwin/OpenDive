using OpenDive.Core.Perception;
using OpenDive.Perception.Capture;

namespace OpenDive.Perception.Observation;

public sealed record ObservationTick(
    ScreenObservation Observation,
    ObservationDelta Delta,
    TimeSpan RecommendedInterval);

/// <summary>
/// Loop-facing observation source. It combines change detection, adaptive capture
/// backoff and the raw observation so the agent can decide whether to send an image.
/// </summary>
public sealed class ObservationStream
{
    private readonly IObservationService _observationService;
    private readonly ObservationChangeTracker _changeTracker;
    private readonly AdaptiveCaptureRateController _rateController;

    public ObservationStream(
        IObservationService observationService,
        ObservationChangeTracker? changeTracker = null,
        AdaptiveCaptureRateController? rateController = null)
    {
        _observationService = observationService ?? throw new ArgumentNullException(nameof(observationService));
        _changeTracker = changeTracker ?? new ObservationChangeTracker();
        _rateController = rateController ?? new AdaptiveCaptureRateController();
    }

    public async Task<ObservationTick> CaptureAsync(
        ObservationOptions options,
        bool agentIsActing,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var observation = await _observationService
            .CaptureAsync(options, cancellationToken)
            .ConfigureAwait(false);
        var delta = _changeTracker.Update(observation);
        var interval = _rateController.Observe(delta.HasRelevantChange, agentIsActing);
        return new ObservationTick(observation, delta, interval);
    }

    public void Reset()
    {
        _changeTracker.Reset();
        _rateController.Reset();
    }
}
