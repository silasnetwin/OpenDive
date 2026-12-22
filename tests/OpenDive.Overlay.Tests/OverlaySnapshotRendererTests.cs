using System.IO;
using System.Runtime.ExceptionServices;
using OpenDive.Core.Display;
using OpenDive.Overlay;

namespace OpenDive.Overlay.Tests;

public sealed class OverlaySnapshotRendererTests
{
    [Fact]
    public void Render_WritesPngOnStaThread()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"OpenDive-overlay-test-{Guid.NewGuid():N}");
        var output = Path.Combine(directory, "guide.png");
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var monitor = new MonitorLayout(
                    "primary",
                    new ScreenRect(0, 0, 1280, 720),
                    new ScreenRect(0, 0, 1280, 680),
                    96,
                    true);
                var scene = OverlayDemoScenarios.CreateGuideScene([monitor], 1);
                new OverlaySnapshotRenderer().Render(scene, monitor, output, maxDimension: 800);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        var bytes = File.ReadAllBytes(output);
        Assert.True(bytes.Length > 1000);
        Assert.Equal(new byte[] { 137, 80, 78, 71 }, bytes[..4]);
        Directory.Delete(directory, recursive: true);
    }
}
