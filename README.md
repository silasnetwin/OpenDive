# OpenDive

Lokaler, quelloffener Computer-Use-Agent für Windows 11 – als funktionaler, eigenständiger Nachbau von ChatGPT Skydive.

OpenDive kombiniert Bildschirmwahrnehmung, Windows UI Automation, präzise Eingaben, ein transparentes Overlay und eine Safety-Schicht, die auch bei Modellfehlern nicht umgangen werden kann. Standardmäßig läuft alles lokal; Cloud-Modelle sind optional und müssen bewusst konfiguriert werden.

> **Status: Phase 4 – Overlay.** Tray-App, Pill, Hotkey, Perception, Automation/Safety und das transparente Multi-Monitor-Overlay sind umgesetzt. Das Overlay zeigt Zielrahmen, Pfeile, Status, Klick-Ripples, die DryRun-Sequenzvorschau und Guide-Schritt-Hinweise. Agent und Voice folgen in den nächsten Phasen.

## Anforderungen

- Windows 11 (x64)
- .NET 10 SDK
- Optional später: Ollama oder ein OpenAI-kompatibler lokaler Endpoint, Whisper-Modelle

## Bauen und starten

```powershell
dotnet build OpenDive.slnx -c Release
dotnet test OpenDive.slnx -c Release
dotnet run --project src/OpenDive.App -c Release
```

Die App startet im System-Tray. `Ctrl+Alt+D` zeigt oder versteckt die Floating Pill, `Esc` blendet sie aus. Über das Tray-Menü erreichst du Einstellungen und Beenden.

Ein Start ohne Oberfläche für die interne Verdrahtungsprüfung:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --self-test
```

Das Ergebnis landet unter `%TEMP%\OpenDive-self-test.txt`.

Eine Perception-Observation inklusive Screenshot, UI-Automation-Baum und Metadaten schreibt der Diagnose-Modus:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --diagnostics observation --output "$env:TEMP\OpenDive-diag"
```

Der Ordner enthält `observation.json`, `uia.json`, `uia.txt` und pro Monitor ein PNG. **Diese Dateien enthalten Bildschirminhalt und sind entsprechend sensibel zu behandeln.**

Die Automation-Testbench für SendInput, Safety-Gates, Companion Modes, Overlay und Kill-Switch:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --testbench
```

Overlay-Snapshots ohne Bildschirmüberdeckung rendern:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --snapshot overlay --output "$env:TEMP\OpenDive-overlay"
```

Kurze Live-Demo über alle Monitore:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --overlay-demo
```

## Datenschutz und Datenablage

Standardmäßig werden keine Screenshots, Audioaufnahmen oder Telemetrie gespeichert oder hochgeladen. Der Diagnose-Modus ist die bewusste Ausnahme und schreibt nur auf expliziten Aufruf. Nicht-geheime Einstellungen und rotierte Logs liegen unter `%LOCALAPPDATA%\OpenDive`. API-Keys werden in späteren Phasen ausschließlich DPAPI-geschützt abgelegt und nie in Logs oder Settings-JSON geschrieben.

## Safety

- Keine Aktion ohne Freigabe der deterministischen Safety-Policy.
- Kritische Aktionen benötigen eine explizite Bestätigung.
- Echte Nutzereingaben pausieren den Agenten; injizierte Agenten-Eingaben nicht.
- Doppeltes `Esc` wird in Phase 3 zum globalen Not-Aus.
- Keine Ausführung auf dem Secure Desktop (UAC/Lock Screen).

Details: [docs/SAFETY.md](docs/SAFETY.md) und [docs/PRIVACY.md](docs/PRIVACY.md).

## Projektstruktur

```text
src/
  OpenDive.App          WPF-Hülle, Tray, Pill, Settings, Komposition
  OpenDive.Core         Domänenmodelle, Interfaces, reine Logik
  OpenDive.Platform     Windows-Integration, Persistenz, Single-Instance
  OpenDive.Perception   Screen Capture und UI Automation (Phase 2)
  OpenDive.Automation   Input-Engine und Safety-Gates (Phase 3)
  OpenDive.Overlay      Transparentes Multi-Monitor-Overlay (Phase 4)
  OpenDive.Agent        Vision-Agent-Loop und Provider (Phase 5)
  OpenDive.Voice        Whisper, VAD und Barge-In (Phase 6)
tests/                  Unit-Tests je Modul
docs/                   Architektur, Safety, Privacy, Phasen
scripts/                Build, Test, Icon-Erzeugung
```

## Roadmap

| Phase | Inhalt |
|---|---|
| 1 | Fundament, Tray, Pill, Hotkey, Settings, Single-Instance |
| 2 | High-Speed Screen Capture und UI-Automation-Parser – **umgesetzt** |
| 3 | Input-Engine, Safety-Gates, `Esc Esc`-Kill-Switch – **umgesetzt** |
| 4 | Transparentes Multi-Monitor-Annotations-Overlay – **umgesetzt** |
| 5 | LLM-Vision-Agent-Loop, Ollama und Cloud-Provider, DPAPI |
| 6 | Lokale Voice-Steuerung, VAD, Whisper, Live-Interrupts |
| 7 | Settings-UI, Custom Instructions, Tests, CI/CD, Installer |

Die erweiterte 1.x-Spezifikation mit Companion Modes, Action-Sequenzen, Verifikation und Provider-Ideen steht in [docs/FEATURE-SPEC-AND-ROADMAP.md](docs/FEATURE-SPEC-AND-ROADMAP.md).

## Lizenz

MIT – siehe [LICENSE](LICENSE).

OpenDive ist ein unabhängiges Projekt. Es steht in keiner Verbindung zu OpenAI und übernimmt keine proprietären Inhalte oder Assets von Skydive.
