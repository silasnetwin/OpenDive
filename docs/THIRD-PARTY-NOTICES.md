# Third-Party Notices

OpenDive wird unter der MIT-Lizenz veröffentlicht. Folgende Abhängigkeiten werden verwendet:

| Komponente | Lizenz | Verwendung |
|---|---|---|
| .NET / WPF / Windows Desktop Runtime | MIT | Laufzeit und UI |
| CommunityToolkit.Mvvm | MIT | MVVM, Observable Models, Commands |
| FlaUI.UIA3 / FlaUI.Core | MIT | UI Automation |
| H.NotifyIcon.Wpf | MIT | System-Tray-Icon |
| NAudio | MIT | WASAPI-Mikrofon-Capture |
| Whisper.net / Whisper.net.Runtime | MIT | Lokale Whisper-Transkription (whisper.cpp) |
| org.k2fsa.sherpa.onnx | Apache-2.0 | Silero-VAD und optionale Parakeet-Transkription |
| System.Speech | MIT | Optionale Windows-SAPI-Sprachausgabe |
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

Das OpenDive-Icon wird durch `scripts/generate-icon.ps1` aus dem Brand-Identity-Sheet als eigenes Projekt-Asset erzeugt.

## Modelle

Es werden keine Modellgewichte mit OpenDive ausgeliefert. Wenn Nutzer lokale Vision-, Whisper-, Silero-VAD- oder Parakeet-Modelle herunterladen, gelten die Lizenzen der jeweiligen Modellanbieter (Whisper: MIT, Silero VAD: MIT, NVIDIA Parakeet TDT v3: CC-BY-4.0). OpenDive dokumentiert sie im Setup und bündelt keine Modelle stillschweigend.

## Design-Referenzen

Die Stitch-Designs unter `docs/design-reference/` wurden für dieses Projekt generiert. Die dort verwendeten Schriftarten (Albert Sans, Commissioner, Source Code Pro) stehen unter der SIL Open Font License; in der WPF-App werden Windows-Systemschriften verwendet.
