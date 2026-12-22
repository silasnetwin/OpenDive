using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenDive.App.Services;
using OpenDive.App.Views;
using OpenDive.Core.Display;
using OpenDive.Core.Hotkeys;
using OpenDive.Core.Privacy;
using OpenDive.Core.Settings;
using OpenDive.Platform;
using OpenDive.Platform.Display;
using OpenDive.Platform.Settings;

namespace OpenDive.App;

/// <summary>
/// Lightweight startup smoke test for --self-test. It validates composition and
/// cross-module wiring without showing a window.
/// </summary>
internal static class AppSelfTest
{
    public static async Task<int> RunAsync(IServiceProvider services, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        var checks = new (string Name, Func<Task> Run)[]
        {
            ("Window composition", () =>
            {
                var pill = services.GetRequiredService<PillWindow>();
                _ = services.GetRequiredService<PillPositioner>();
                var settingsWindow = new SettingsWindow(
                    services.GetRequiredService<AppPaths>(),
                    settings);
                pill.PrepareForShutdown();
                pill.Close();
                settingsWindow.Close();
                return Task.CompletedTask;
            }),
            ("Hotkey parse/format", () =>
            {
                if (!HotkeyGesture.TryParse("Ctrl+Shift+Space", out var gesture)
                    || gesture.ToString() != "Ctrl+Shift+Space")
                {
                    throw new InvalidOperationException("Hotkey roundtrip failed.");
                }

                return Task.CompletedTask;
            }),
            ("Secret redaction", () =>
            {
                var redacted = SecretRedactor.Redact("Authorization: Bearer sk-abcdefghijklmnopqrstuvwxyz");
                if (redacted.Contains("sk-abcdefghijklmnopqrstuvwxyz", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Secret was not redacted.");
                }

                return Task.CompletedTask;
            }),
            ("Pill placement", () =>
            {
                var monitors = new[]
                {
                    new MonitorLayout("primary", new ScreenRect(0, 0, 1920, 1080), new ScreenRect(0, 0, 1920, 1040), 96, true),
                    new MonitorLayout("secondary", new ScreenRect(-1280, 0, 1280, 1024), new ScreenRect(-1280, 0, 1280, 984), 144, false),
                };
                var placement = PillPlacementCalculator.Calculate(
                    monitors,
                    new ScreenPoint(-100, 100),
                    pillWidth: 560,
                    pillHeight: 96);
                if (placement.MonitorDeviceName != "secondary")
                {
                    throw new InvalidOperationException("Pill did not choose the monitor containing the cursor.");
                }

                return Task.CompletedTask;
            }),
            ("Settings roundtrip", async () =>
            {
                var temporaryRoot = Path.Combine(Path.GetTempPath(), $"OpenDive-self-test-{Guid.NewGuid():N}");
                try
                {
                    var paths = new AppPaths(temporaryRoot);
                    using var store = new JsonSettingsStore(paths, NullLogger<JsonSettingsStore>.Instance);
                    var expected = settings with
                    {
                        Pill = settings.Pill with { Left = 120, Top = 240 },
                    };
                    await store.SaveAsync(expected).ConfigureAwait(false);
                    var actual = await store.LoadAsync().ConfigureAwait(false);
                    if (actual.Pill.Left != 120 || actual.Pill.Top != 240)
                    {
                        throw new InvalidOperationException("Settings did not roundtrip.");
                    }
                }
                finally
                {
                    if (Directory.Exists(temporaryRoot))
                    {
                        Directory.Delete(temporaryRoot, recursive: true);
                    }
                }
            }),
            ("Monitor enumeration", () =>
            {
                var monitors = new WindowsMonitorService().GetMonitors();
                if (monitors.Count == 0)
                {
                    throw new InvalidOperationException("No monitors were reported.");
                }

                return Task.CompletedTask;
            }),
        };

        var lines = new List<string>();
        var failed = false;
        foreach (var check in checks)
        {
            try
            {
                await check.Run().ConfigureAwait(false);
                lines.Add($"PASS {check.Name}");
            }
            catch (Exception exception)
            {
                failed = true;
                lines.Add($"FAIL {check.Name}: {exception.GetType().Name}: {exception.Message}");
            }
        }

        var reportPath = Path.Combine(Path.GetTempPath(), "OpenDive-self-test.txt");
        await File.WriteAllLinesAsync(reportPath, lines).ConfigureAwait(false);
        return failed ? 1 : 0;
    }
}
