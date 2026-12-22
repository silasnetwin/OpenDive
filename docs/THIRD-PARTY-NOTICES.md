# Third-Party Notices

OpenDive wird unter der MIT-Lizenz veröffentlicht. Folgende Abhängigkeiten werden verwendet:

| Komponente | Lizenz | Verwendung |
|---|---|---|
| .NET / WPF / Windows Desktop Runtime | MIT | Laufzeit und UI |
| CommunityToolkit.Mvvm | MIT | MVVM, Observable Models, Commands |
| FlaUI.UIA3 / FlaUI.Core | MIT | UI Automation |
| H.NotifyIcon.Wpf | MIT | System-Tray-Icon |
| Vortice.Direct3D11 / Vortice.DXGI | MIT | DXGI Desktop Duplication und D3D11 |
| Microsoft.Extensions.DependencyInjection | MIT | Komposition |
| Microsoft.Extensions.Logging / Abstractions | MIT | Logging-Fassade |
| Serilog | Apache-2.0 | Logging |
| Serilog.Extensions.Logging | Apache-2.0 | Logging-Brücke |
| Serilog.Sinks.Debug | Apache-2.0 | Debug-Ausgabe |
| Serilog.Sinks.File | Apache-2.0 | Rotierende Datei-Logs |
| xUnit.net | Apache-2.0 | Tests |
| xunit.runner.visualstudio | Apache-2.0 | Testadapter |
| Microsoft.NET.Test.Sdk | MIT | Testhost |
| coverlet.collector | MIT | Coverage |

Das OpenDive-Icon wird durch `scripts/generate-icon.ps1` als eigenes Projekt-Asset erzeugt.

## Modelle

Es werden keine Modellgewichte mit OpenDive ausgeliefert. Wenn Nutzer später lokale Vision-, Whisper- oder VAD-Modelle herunterladen, gelten die Lizenzen der jeweiligen Modellanbieter. OpenDive wird diese Lizenzen im Setup dokumentieren und nicht stillschweigend Modelle bündeln.
