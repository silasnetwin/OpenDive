using OpenDive.Core.Display;
using OpenDive.Core.Perception;
using OpenDive.Perception.Observation;

namespace OpenDive.Perception.Tests;

public sealed class FrameImageEncoderTests
{
    private static readonly byte[] TwoByTwoBgra =
    [
        255, 0, 0, 255,
        0, 255, 0, 255,
        0, 0, 255, 255,
        255, 255, 255, 255,
    ];

    [Fact]
    public void Encode_Png_ProducesPngPayload()
    {
        var encoded = new FrameImageEncoder().Encode(CreateFrame(), ObservationImageFormat.Png, 0, 80);

        Assert.Equal("image/png", encoded.MediaType);
        Assert.Equal(2, encoded.Width);
        Assert.Equal(2, encoded.Height);
        Assert.True(encoded.Data.Length > 8);
        Assert.Equal(new byte[] { 137, 80, 78, 71 }, encoded.Data[..4]);
    }

    [Fact]
    public void Encode_Jpeg_ScalesToMaximumDimension()
    {
        var encoded = new FrameImageEncoder().Encode(CreateFrame(), ObservationImageFormat.Jpeg, 1, 70);

        Assert.Equal("image/jpeg", encoded.MediaType);
        Assert.Equal(1, encoded.Width);
        Assert.Equal(1, encoded.Height);
        Assert.Equal(new byte[] { 255, 216 }, encoded.Data[..2]);
    }

    [Fact]
    public void Encode_ValidatesArguments()
    {
        var encoder = new FrameImageEncoder();
        Assert.Throws<ArgumentOutOfRangeException>(
            () => encoder.Encode(CreateFrame(), ObservationImageFormat.Png, -1, 80));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => encoder.Encode(CreateFrame(), ObservationImageFormat.Jpeg, 0, 0));
    }

    private static CapturedFrame CreateFrame() =>
        new(
            new MonitorLayout("display", new ScreenRect(0, 0, 2, 2), new ScreenRect(0, 0, 2, 2), 96, true),
            2,
            2,
            8,
            TwoByTwoBgra,
            [],
            [],
            IsProtectedContent: false,
            UsedFallback: false,
            CapturedAt: DateTimeOffset.UtcNow);
}
