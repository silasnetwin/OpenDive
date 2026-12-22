using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;

namespace OpenDive.App.Services;

/// <summary>
/// Renders the pill in representative states over dark and light desktop
/// backgrounds so the glass look can be reviewed without screen capture.
/// </summary>
internal static class PillSnapshotRenderer
{
    private const double Scale = 1.5;

    public static IReadOnlyList<string> Render(PillWindow window, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        Directory.CreateDirectory(outputDirectory);
        var viewModel = window.DataContext as PillViewModel
            ?? throw new InvalidOperationException("The pill has no view model.");
        var content = window.Content as FrameworkElement
            ?? throw new InvalidOperationException("The pill has no content.");
        var size = new Size(window.Width, window.Height);
        var states = new (string Name, Action Apply)[]
        {
            ("idle", () =>
            {
                viewModel.HideConfirmation();
                viewModel.IsListening = false;
                viewModel.ApplyStatus(new AgentRuntimeStatus(
                    AgentState.Idle,
                    "Bereit",
                    0,
                    IsRunning: false,
                    IsPaused: false,
                    CompanionMode.Drive,
                    "Ollama · qwen2.5vl:7b"));
            }),
            ("listening", () =>
            {
                viewModel.HideConfirmation();
                viewModel.ApplyStatus(new AgentRuntimeStatus(
                    AgentState.Executing,
                    "Formular ausfüllen und speichern",
                    3,
                    IsRunning: true,
                    IsPaused: false,
                    CompanionMode.Drive,
                    "Ollama · qwen2.5vl:7b"));
                viewModel.IsListening = true;
                viewModel.WaveformLevels =
                [
                    0.15f, 0.42f, 0.78f, 0.31f, 0.62f, 0.94f, 0.48f, 0.72f, 0.25f,
                    0.55f, 0.88f, 0.37f, 0.68f, 0.22f, 0.51f, 0.33f, 0.19f, 0.11f,
                ];
            }),
            ("confirm", () =>
            {
                viewModel.IsListening = false;
                viewModel.WaveformLevels = new float[PillViewModel.WaveformBarCount];
                viewModel.ApplyStatus(new AgentRuntimeStatus(
                    AgentState.AwaitingConfirmation,
                    "Kritische Aktion wartet auf Freigabe",
                    4,
                    IsRunning: true,
                    IsPaused: false,
                    CompanionMode.Drive,
                    "Ollama · qwen2.5vl:7b"));
                viewModel.ShowConfirmation(
                    new ConfirmationRequest(
                        "Datei endgültig löschen?",
                        "Kritische Aktion: Datei löschen",
                        @"C:\Users\silas\Documents\bericht.pdf · InvokeElement",
                        ActionRisk.High,
                        "bericht.pdf"),
                    14);
            }),
        };
        var backgrounds = new (string Suffix, Brush Brush)[]
        {
            ("dark", Gradient("#1E293B", "#0B1120", "#0E7490")),
            ("light", Gradient("#F8FAFC", "#CBD5E1", "#E0F2FE")),
        };

        var written = new List<string>();
        foreach (var (name, apply) in states)
        {
            apply();
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            var shot = RenderVisual(content, size);
            foreach (var (suffix, background) in backgrounds)
            {
                var path = Path.Combine(outputDirectory, $"pill-{name}-{suffix}.png");
                Save(Composite(shot, size, background), path);
                written.Add(path);
            }
        }

        return written;
    }

    private static BitmapSource RenderVisual(Visual visual, Size size)
    {
        var bitmap = new RenderTargetBitmap(
            (int)Math.Round(size.Width * Scale),
            (int)Math.Round(size.Height * Scale),
            96 * Scale,
            96 * Scale,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static BitmapSource Composite(BitmapSource foreground, Size size, Brush background)
    {
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(background, null, new Rect(size));
            drawing.DrawImage(foreground, new Rect(size));
        }

        return RenderVisual(visual, size);
    }

    private static void Save(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static Brush Gradient(string start, string end, string glow)
    {
        var brush = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(start),
            (Color)ColorConverter.ConvertFromString(end),
            new Point(0, 0),
            new Point(1, 1));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(glow), 0.55));
        return brush;
    }
}
