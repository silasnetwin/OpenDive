using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.Observation;

/// <summary>
/// Converts raw BGRA frames into compact PNG/JPEG payloads for the agent and diagnostics.
/// </summary>
public sealed class FrameImageEncoder
{
    public EncodedImage Encode(
        CapturedFrame frame,
        ObservationImageFormat format,
        int maxDimension,
        int jpegQuality)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (maxDimension < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDimension));
        }

        if (jpegQuality is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(jpegQuality));
        }

        BitmapSource source = BitmapSource.Create(
            frame.Width,
            frame.Height,
            96,
            96,
            PixelFormats.Bgra32,
            palette: null,
            frame.Pixels,
            frame.Stride);
        source.Freeze();

        if (maxDimension > 0 && Math.Max(source.PixelWidth, source.PixelHeight) > maxDimension)
        {
            var scale = (double)maxDimension / Math.Max(source.PixelWidth, source.PixelHeight);
            var scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            scaled.Freeze();
            source = scaled;
        }

        BitmapEncoder encoder = format switch
        {
            ObservationImageFormat.Png => new PngBitmapEncoder(),
            ObservationImageFormat.Jpeg => new JpegBitmapEncoder { QualityLevel = jpegQuality },
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
        encoder.Frames.Add(BitmapFrame.Create(source));

        using var stream = new MemoryStream();
        encoder.Save(stream);
        return new EncodedImage(
            format == ObservationImageFormat.Png ? "image/png" : "image/jpeg",
            source.PixelWidth,
            source.PixelHeight,
            stream.ToArray());
    }
}
