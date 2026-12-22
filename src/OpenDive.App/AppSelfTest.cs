using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenDive.Agent.Providers;
using OpenDive.Agent.Secrets;
using OpenDive.App.Mcp;
using OpenDive.App.Services;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;
using OpenDive.Automation.Input;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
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
            ("Input hooks", () =>
            {
                _ = services.GetRequiredService<UserInputMonitor>();
                return Task.CompletedTask;
            }),
            ("Overlay observer", () =>
            {
                _ = services.GetRequiredService<IActionObserver>();
                return Task.CompletedTask;
            }),
            ("Input backend", () =>
            {
                _ = services.GetRequiredService<IInputBackend>();
                return Task.CompletedTask;
            }),
            ("UIA service", () =>
            {
                _ = services.GetRequiredService<OpenDive.Core.Perception.IUiAutomationService>();
                return Task.CompletedTask;
            }),
            ("Confirmation service", () =>
            {
                _ = services.GetRequiredService<IConfirmationService>();
                return Task.CompletedTask;
            }),
            ("Execution controller", () =>
            {
                _ = services.GetRequiredService<IExecutionControl>();
                return Task.CompletedTask;
            }),
            ("Action executor", () =>
            {
                _ = services.GetRequiredService<IActionExecutor>();
                return Task.CompletedTask;
            }),
            ("Agent runtime", () =>
            {
                _ = services.GetRequiredService<AgentRuntimeService>();
                return Task.CompletedTask;
            }),
            ("Pill view model", () =>
            {
                _ = services.GetRequiredService<PillViewModel>();
                return Task.CompletedTask;
            }),
            ("Pill window", () =>
            {
                var pill = services.GetRequiredService<PillWindow>();
                pill.PrepareForShutdown();
                pill.Close();
                return Task.CompletedTask;
            }),
            ("Pill positioner", () =>
            {
                _ = services.GetRequiredService<PillPositioner>();
                return Task.CompletedTask;
            }),
            ("Tray flyout", () =>
            {
                var flyout = new TrayFlyoutWindow(
                    services.GetRequiredService<PillViewModel>(),
                    () => { },
                    () => { },
                    () => { });
                flyout.Close();
                return Task.CompletedTask;
            }),
            ("Onboarding window", () =>
            {
                var onboarding = new OnboardingWindow(
                    services.GetRequiredService<AppPaths>(),
                    settings,
                    services.GetRequiredService<ISettingsStore>(),
                    services.GetRequiredService<ProviderFactory>(),
                    services.GetRequiredService<ModelDownloadService>());
                onboarding.Close();
                return Task.CompletedTask;
            }),
            ("MCP handler", () =>
            {
                _ = services.GetRequiredService<McpToolHandler>();
                return Task.CompletedTask;
            }),
            ("Model catalog integrity", () =>
            {
                foreach (var entry in ModelCatalog.Entries)
                {
                    if (entry.Sha256.Length != 64 || entry.SizeBytes <= 0 || string.IsNullOrWhiteSpace(entry.Url))
                    {
                        throw new InvalidOperationException($"Invalid catalog entry: {entry.Id}");
                    }
                }

                return Task.CompletedTask;
            }),
            ("Settings window", () =>
            {
                var settingsWindow = new SettingsWindow(
                    services.GetRequiredService<AppPaths>(),
                    settings,
                    services.GetRequiredService<ISettingsStore>(),
                    services.GetRequiredService<ISecretStore>(),
                    services.GetRequiredService<ProviderFactory>(),
                    services.GetRequiredService<OpenDive.Core.Voice.ISpeechSynthesizer>(),
                    services.GetRequiredService<ModelDownloadService>(),
                    services.GetRequiredService<OpenDive.Platform.Sessions.SessionHistoryStore>());
                settingsWindow.Close();
                return Task.CompletedTask;
            }),
            ("Hotkey parse/format", () =>
            {
                if (!HotkeyGesture.TryParse("Ctrl+Alt+D", out var gesture)
                    || gesture.ToString() != "Ctrl+Alt+D")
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
            ("Secret store roundtrip", async () =>
            {
                var temporaryRoot = Path.Combine(Path.GetTempPath(), $"OpenDive-secrets-{Guid.NewGuid():N}");
                try
                {
                    using var store = new DpapiSecretStore(new AppPaths(temporaryRoot));
                    await store.SetAsync("self-test", "geheimer-wert").ConfigureAwait(false);
                    var value = await store.GetAsync("self-test").ConfigureAwait(false);
                    if (value != "geheimer-wert")
                    {
                        throw new InvalidOperationException("The secret did not roundtrip.");
                    }

                    await store.DeleteAsync("self-test").ConfigureAwait(false);
                    if (await store.GetAsync("self-test").ConfigureAwait(false) is not null)
                    {
                        throw new InvalidOperationException("The secret was not deleted.");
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
            ("Agent composition", () =>
            {
                var runtime = services.GetRequiredService<AgentRuntimeService>();
                if (string.IsNullOrWhiteSpace(runtime.ProviderText))
                {
                    throw new InvalidOperationException("The agent runtime has no provider description.");
                }

                return Task.CompletedTask;
            }),
        };

        var lines = new List<string>();
        var failed = false;
        var reportPath = Path.Combine(Path.GetTempPath(), "OpenDive-self-test.txt");
        File.WriteAllText(reportPath, string.Empty);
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

            // Written after every check so a hang points at the check that never finished.
            // The write stays synchronous so window checks keep running on the STA thread.
            File.WriteAllLines(reportPath, lines);
        }

        return failed ? 1 : 0;
    }
}
