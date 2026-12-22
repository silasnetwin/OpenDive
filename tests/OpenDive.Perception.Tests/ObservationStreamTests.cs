using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.Capture;
using OpenDive.Perception.Observation;

namespace OpenDive.Perception.Tests;

public sealed class ObservationStreamTests
{
    [Fact]
    public async Task Capture_TracksChangesAndAdaptsInterval()
    {
        var observation = CreateObservation("a", 1);
        var service = new FakeObservationService([observation, observation, observation]);
        var stream = new ObservationStream(
            service,
            new ObservationChangeTracker(),
            new AdaptiveCaptureRateController(
                TimeSpan.FromMilliseconds(10),
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(10)));

        var first = await stream.CaptureAsync(new ObservationOptions(), agentIsActing: false);
        var second = await stream.CaptureAsync(new ObservationOptions(), agentIsActing: false);
        var acting = await stream.CaptureAsync(new ObservationOptions(), agentIsActing: true);

        Assert.True(first.Delta.HasRelevantChange);
        Assert.Equal(TimeSpan.FromMilliseconds(10), first.RecommendedInterval);
        Assert.False(second.Delta.HasRelevantChange);
        Assert.True(second.RecommendedInterval > TimeSpan.FromMilliseconds(10));
        Assert.Equal(TimeSpan.FromMilliseconds(10), acting.RecommendedInterval);
    }

    [Fact]
    public async Task Reset_ForgetsPreviousObservation()
    {
        var observation = CreateObservation("a", 1);
        var stream = new ObservationStream(new FakeObservationService([observation, observation]));
        await stream.CaptureAsync(new ObservationOptions(), agentIsActing: false);

        stream.Reset();
        var afterReset = await stream.CaptureAsync(new ObservationOptions(), agentIsActing: false);

        Assert.True(afterReset.Delta.HasRelevantChange);
    }

    private static ScreenObservation CreateObservation(string value, byte imageByte)
    {
        var tree = new UiTreeSnapshot(
            DateTimeOffset.UtcNow,
            "Window",
            42,
            "test",
            100,
            100,
            [
                new UiElementSnapshot(
                    "e0001",
                    null,
                    0,
                    "Button",
                    "Save",
                    "SaveButton",
                    new ScreenRect(10, 20, 30, 20),
                    IsEnabled: true,
                    IsOffscreen: false,
                    IsPassword: false,
                    value,
                    [],
                    42,
                    0,
                    "1.2"),
            ],
            Truncated: false,
            TimedOut: false,
            HadErrors: false,
            TimeSpan.Zero);
        var monitor = new MonitorLayout(
            "display",
            new ScreenRect(0, 0, 100, 100),
            new ScreenRect(0, 0, 100, 100),
            96,
            true);
        return new ScreenObservation(
            DateTimeOffset.UtcNow,
            tree,
            [new MonitorObservation(
                monitor,
                new EncodedImage("image/png", 10, 10, [imageByte]),
                [new ScreenRect(0, 0, 10, 10)])],
            new ScreenPoint(0, 0),
            IsDegraded: false,
            []);
    }

    private sealed class FakeObservationService : IObservationService
    {
        private readonly Queue<ScreenObservation> _observations;
        private ScreenObservation? _last;

        public FakeObservationService(IEnumerable<ScreenObservation> observations)
        {
            _observations = new Queue<ScreenObservation>(observations);
        }

        public Task<ScreenObservation> CaptureAsync(
            ObservationOptions options,
            CancellationToken cancellationToken = default)
        {
            if (_observations.TryDequeue(out var observation))
            {
                _last = observation;
            }

            return Task.FromResult(_last
                ?? throw new InvalidOperationException("No observation available."));
        }
    }
}
