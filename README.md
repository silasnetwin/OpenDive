# OpenDive

Lokaler, quelloffener Computer-Use-Agent für Windows 11 – als funktionaler, eigenständiger Nachbau von ChatGPT Skydive.

OpenDive kombiniert Bildschirmwahrnehmung, Windows UI Automation, präzise Eingaben, ein transparentes Overlay und eine Safety-Schicht, die auch bei Modellfehlern nicht umgangen werden kann. Standardmäßig läuft alles lokal; Cloud-Modelle sind optional und müssen bewusst konfiguriert werden.

> **Status: Phase 6 – Voice.** Tray-App, Pill, Perception, Automation/Safety, Overlay, der Vision-Agent-Loop mit Providern und DPAPI-Secrets sowie die lokale Voice-Pipeline (WASAPI, VAD, Whisper/Sherpa, Barge-in, SAPI-TTS) sind umgesetzt. Phase 7 bringt die vollständige Settings-UI und den Release.

## Anforderungen

- Windows 11 (x64)
- .NET 10 SDK
- Optional: Ollama oder ein OpenAI-kompatibler lokaler Endpoint (LM Studio, llama.cpp); Cloud-Keys für OpenAI, Anthropic, Gemini oder OpenRouter sind optional
- Optional: lokale Voice-Modelle (Whisper ggml, Silero-VAD ONNX, Parakeet TDT) im Models-Ordner – siehe [docs/VOICE.md](docs/VOICE.md)

## Bauen und starten

```powershell
dotnet build OpenDive.slnx -c Release
dotnet test OpenDive.slnx -c Release
dotnet run --project src/OpenDive.App -c Release
```

Die App startet im System-Tray. `Ctrl+Alt+D` zeigt oder versteckt die Floating Pill, `Esc` blendet sie aus. Über das Tray-Menü erreichst du Einstellungen und Beenden.

Die Pill bündelt Zieleingabe, Companion Modes (`Drive`, `Dry Run`, `Background`, `Guide`), Agenten-Status, die 18-Balken-Wellenform und Bestätigungs-Gates. Enter startet eine Aufgabe; während einer Session sendet Enter den Text als Barge-in. `Pause`/`Fortsetzen` und `Stopp` liegen direkt in der Pill, doppeltes `Esc` bleibt der globale Not-Aus. Das Mikrofon-Symbol startet die lokale Spracheingabe; erkannte Sprache pausiert einen laufenden Agenten sofort (Barge-in).

Provider, Modelle, API-Keys und Voice-Optionen werden in den Einstellungen gepflegt. Keys landen ausschließlich DPAPI-geschützt in `%LOCALAPPDATA%\OpenDive\secrets.dat`; Cloud-Screenshots sind standardmäßig aus. Voice-Modelle kommen in `%LOCALAPPDATA%\OpenDive\models` und werden nicht mitgeliefert.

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

Pill-Zustände (Idle, Running, Bestätigung) über dunklem und hellem Hintergrund rendern:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --snapshot pill --output "$env:TEMP\OpenDive-pill"
```

Kurze Live-Demo über alle Monitore:

```powershell
dotnet run --project src/OpenDive.App -c Release -- --overlay-demo
```

## Datenschutz und Datenablage

Standardmäßig werden keine Screenshots, Audioaufnahmen oder Telemetrie gespeichert oder hochgeladen. Der Diagnose-Modus ist die bewusste Ausnahme und schreibt nur auf expliziten Aufruf. Nicht-geheime Einstellungen und rotierte Logs liegen unter `%LOCALAPPDATA%\OpenDive`. API-Keys werden ausschließlich DPAPI-geschützt abgelegt und nie in Logs oder Settings-JSON geschrieben. Cloud-Provider erhalten Screenshots nur nach expliziter Zustimmung; geheimnisähnliche UIA-Werte werden vorher redigiert.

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
| 5 | LLM-Vision-Agent-Loop, Ollama und Cloud-Provider, DPAPI – **umgesetzt** |
| 6 | Lokale Voice-Steuerung, VAD, Whisper, Live-Interrupts – **umgesetzt** |
| 7 | Settings-UI, Custom Instructions, Tests, CI/CD, Installer |

Die erweiterte 1.x-Spezifikation mit Companion Modes, Action-Sequenzen, Verifikation und Provider-Ideen steht in [docs/FEATURE-SPEC-AND-ROADMAP.md](docs/FEATURE-SPEC-AND-ROADMAP.md).

## Lizenz

MIT – siehe [LICENSE](LICENSE).

OpenDive ist ein unabhängiges Projekt. Es steht in keiner Verbindung zu OpenAI und übernimmt keine proprietären Inhalte oder Assets von Skydive.
