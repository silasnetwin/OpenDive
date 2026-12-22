using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenDive.Core.Display;

namespace OpenDive.Overlay;

/// <summary>
/// Renders an overlay scene off-screen for snapshots and documentation. It uses the
/// same drawing code as the live overlay, so visual regressions are reviewable.
/// </summary>
public sealed class OverlaySnapshotRenderer
{
    private readonly OverlayLayoutEngine _layoutEngine;

    public OverlaySnapshotRenderer(OverlayLayoutEngine? layoutEngine = null)
    {
        _layoutEngine = layoutEngine ?? new OverlayLayoutEngine();
    }

    public string Render(
        OverlayScene scene,
        MonitorLayout monitor,
        string outputPath,
        int maxDimension = 1400,
        double animationSeconds = 0.4)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (maxDimension <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDimension));
        }

        var frame = _layoutEngine.Project(scene, monitor);
        var scale = Math.Max(0.5, monitor.Dpi / 96.0);
        var pixelWidth = Math.Max(1, monitor.Bounds.Width);
        var pixelHeight = Math.Max(1, monitor.Bounds.Height);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var background = new LinearGradientBrush(
                Color.FromRgb(11, 11, 14),
                Color.FromRgb(20, 20, 24),
                135);
            background.Freeze();
            context.DrawRectangle(background, null, new Rect(0, 0, frame.WidthDip, frame.HeightDip));
            OverlayDrawing.Draw(context, frame, animationSeconds, scale);
        }

        var bitmap = new RenderTargetBitmap(
            pixelWidth,
            pixelHeight,
            monitor.Dpi,
            monitor.Dpi,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);
        BitmapSource output = bitmap;
        var largest = Math.Max(pixelWidth, pixelHeight);
        if (largest > maxDimension)
        {
            var downscale = maxDimension / (double)largest;
            var transformed = new TransformedBitmap(bitmap, new ScaleTransform(downscale, downscale));
            transformed.Freeze();
            output = transformed;
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(output));
        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(outputPath);
        encoder.Save(stream);
        return outputPath;
    }
}
