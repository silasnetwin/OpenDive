using OpenDive.Core.Agent;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.Observation;

/// <summary>
/// Adapts the loop-facing ObservationStream to the agent's observation contract.
/// The default keeps only the active monitor to reduce model tokens.
/// </summary>
public sealed class AgentObservationSource : IAgentObservationSource
{
    private readonly ObservationStream _stream;
    private readonly ObservationOptions _options;

    public AgentObservationSource(
        ObservationStream stream,
        ObservationOptions? options = null)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _options = options ?? new ObservationOptions
        {
            IncludeAllMonitors = false,
            MaxImageDimension = 1280,
            ImageFormat = ObservationImageFormat.Jpeg,
            JpegQuality = 80,
        };
    }

    public async Task<ScreenObservation> CaptureAsync(
        bool agentIsActing,
        CancellationToken cancellationToken = default)
    {
        var tick = await _stream.CaptureAsync(_options, agentIsActing, cancellationToken)
            .ConfigureAwait(false);
        return tick.Observation;
    }
}
