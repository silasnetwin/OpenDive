using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;

namespace OpenDive.App.Services;

/// <summary>
/// Offscreen renders of the Control Center sections for design review and the
/// README. It uses the real XAML and view model, so layout regressions show up.
/// </summary>
internal static class SettingsSnapshotRenderer
{
    private const double Scale = 1.25;

    public static IReadOnlyList<string> Render(SettingsWindow window, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        Directory.CreateDirectory(outputDirectory);
        var viewModel = window.DataContext as SettingsWindowViewModel
            ?? throw new InvalidOperationException("The settings window has no view model.");
        var content = window.Content as FrameworkElement
            ?? throw new InvalidOperationException("The settings window has no content.");
        var size = new Size(window.Width, window.Height);
        var sections = new[]
        {
            SettingsSection.General,
            SettingsSection.Models,
            SettingsSection.Voice,
            SettingsSection.Safety,
            SettingsSection.Instructions,
            SettingsSection.History,
            SettingsSection.About,
        };

        var written = new List<string>();
        foreach (var section in sections)
        {
            viewModel.SelectedSectionItem = viewModel.Sections.First(item => item.Section == section);
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            var foreground = new RenderTargetBitmap(
                (int)Math.Round(size.Width * Scale),
                (int)Math.Round(size.Height * Scale),
                96 * Scale,
                96 * Scale,
                PixelFormats.Pbgra32);
            foreground.Render(content);
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                // The Window background is not part of its content visual.
                drawing.DrawRectangle(
                    new SolidColorBrush(Color.FromRgb(11, 11, 14)),
                    null,
                    new Rect(size));
                drawing.DrawImage(foreground, new Rect(size));
            }

            var bitmap = new RenderTargetBitmap(
                (int)Math.Round(size.Width * Scale),
                (int)Math.Round(size.Height * Scale),
                96 * Scale,
                96 * Scale,
                PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var path = Path.Combine(outputDirectory, $"settings-{section.ToString().ToLowerInvariant()}.png");
            using var stream = File.Create(path);
            encoder.Save(stream);
            written.Add(path);
        }

        return written;
    }
}
