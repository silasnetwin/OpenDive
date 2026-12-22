# OpenDive

Lokaler, quelloffener Computer-Use-Agent für Windows 11 – als funktionaler, eigenständiger Nachbau von ChatGPT Skydive.

OpenDive kombiniert Bildschirmwahrnehmung, Windows UI Automation, präzise Eingaben, ein transparentes Overlay, einen verifizierenden Vision-Agent-Loop, lokale Spracheingabe und eine Safety-Schicht, die auch bei Modellfehlern nicht umgangen werden kann. Standardmäßig läuft alles lokal; Cloud-Modelle sind optional und müssen bewusst konfiguriert werden.

> **Status: Phase 7 – Release.** Alle sieben Phasen sind umgesetzt: Perception, Automation/Safety, Overlay, Agent/Provider, Voice und das Control Center inklusive Onboarding, Session-History, MCP-Server, CI/CD und Inno-Setup-Installer.

## Screenshots

Die Bilder sind gerenderte Snapshots der echten WPF-Oberflächen (`--snapshot pill|overlay|settings`), keine Desktopaufnahmen.

| Pill – bereit | Pill – hört zu | Pill – Bestätigung |
|---|---|---|
| ![Pill idle](docs/screenshots/pill-idle-dark.png) | ![Pill listening](docs/screenshots/pill-listening-dark.png) | ![Pill confirmation](docs/screenshots/pill-confirm-dark.png) |

| Control Center – Modelle | Control Center – Voice |
|---|---|
| ![Settings models](docs/screenshots/settings-models.png) | ![Settings voice](docs/screenshots/settings-voice.png) |

Dry-Run-Overlay: ![Overlay dry run](docs/screenshots/overlay-dryrun.png)

## Features

**Wahrnehmung**
- DXGI Desktop Duplication pro Monitor, GDI-Fallback, Frame-Broker ohne Queue-Wachstum
- UI-Automation-Parser mit stabilen Element-IDs, Limits und Deadline; Passwortwerte werden nie gelesen
- Adaptive Capture-Raten und Change-Detection über Dirty-Rects

**Automation & Safety**
- Action-Sequenzen mit mehreren Schritten pro Turn
- Ziel-Revalidierung vor jedem Schritt (verschwundene/mehrdeutige Fenster brechen ab)
- `SendInput` mit Markierung injizierter Events, human-like Mauspfaden
- Companion Modes: Drive, Dry Run, Background, Guide
- Semantische UIA-Aktionen (Focus, Invoke, SetValue, Toggle, Select)
- Safety-Policy mit Risikoklassen und default-deny Confirmation Gates
- Doppel-Esc-Not-Aus, Stopp-Button, Pause bei echter Nutzereingabe

**Overlay**
- Ein klickdurchlässiges, nicht aktivierendes Topmost-Fenster pro Monitor
- Zielrahmen, Pfeile, Step-Badges, Status-/Instruction-Karten, Klick-Ripples
- DryRun-Sequenzvorschau und Guide-Schritte

**Agent & Provider**
- Strukturiertes JSON-Aktionsschema mit Validator und Reparatur-Turn
- `done=true` nur mit bestätigter Outcome-Verifikation (UIA/Screen-Diff)
- Stuck-Detection, History-Fensterung, Multi-Step-Kontext und Barge-in
- Zero-LLM Fast Path für eindeutige lokale Befehle
- Ollama (inkl. `/api/tags`), OpenAI, Anthropic, Gemini, OpenRouter, Custom OpenAI-kompatibel, Codex CLI
- DPAPI-verschlüsselte API-Keys (`secrets.dat`), Cloud-Redaction und Screenshot-Gate
- Prompt-Injection-Defenses durch klar delimitierte Untrusted-Daten

**Voice**
- NAudio/WASAPI-Capture, Resampling, 18-Balken-Spektrum
- Silero-VAD über sherpa-onnx mit Energy-Fallback, Utterance-Segmentierung
- Whisper.net und optional Sherpa-ONNX (Parakeet TDT v3)
- Barge-in mit sofortiger Pause und TTS-Stopp (`< 200 ms` getestet), Echo-Guard, Intent-Buffer
- Optionale Windows-SAPI-Sprachausgabe

**UI & Betrieb**
- Liquid-Glass-Pill mit Zielfeld, Companion Modes, Status, Wellenform und inline Bestätigungs-Gate
- Control Center mit Sidebar für Allgemein, Modelle & Provider, Voice & Audio, Safety & Speed, Custom Instructions, Hotkeys, Privacy, Session-History und Über
- Liquid-Glass-Tray-Flyout, Erststart-Onboarding
- 1-Klick-Modell-Downloader mit Fortschritt und SHA256-Prüfung
- Session-History/Benchmarking (letzte 50 Aufgaben, löschbar)
- Optionaler stdio-MCP-Server (`--mcp`) mit Einzelbestätigung pro Aktion
- GitHub Actions CI/CD, Publish-/Release-Skripte, Per-User-Inno-Setup-Installer

## Anforderungen

- Windows 11 (x64)
- .NET 10 SDK
- Optional: Ollama oder ein OpenAI-kompatibler lokaler Endpoint (LM Studio, llama.cpp); Cloud-Keys für OpenAI, Anthropic, Gemini oder OpenRouter
- Optional: lokale Voice-Modelle (Whisper ggml, Silero-VAD ONNX, Parakeet TDT) im Models-Ordner

## Schnellstart

```powershell
dotnet build OpenDive.slnx -c Release
dotnet test OpenDive.slnx -c Release
dotnet run --project src/OpenDive.App -c Release
```

Die App startet im System-Tray. `Ctrl+Alt+D` zeigt oder versteckt die Floating Pill, `Esc` blendet sie aus. Beim ersten Start öffnet sich das Onboarding. Provider, Modelle, API-Keys und Voice-Optionen liegen im Control Center (Tray → Einstellungen).

## Shortcuts

| Kürzel | Aktion |
|---|---|
| `Ctrl+Alt+D` | Pill ein-/ausblenden (konfigurierbar) |
| `Enter` | Aufgabe starten bzw. Barge-in senden |
| `Esc` | Pill ausblenden |
| `Esc Esc` | Not-Aus während einer Session |
| Pill `Pause`/`▶` | Agent pausieren/fortsetzen |
| Pill `■` | Agent stoppen |

## Konfiguration

- **Modelle & Provider:** Provider wählen, Ollama-Verbindung testen, Modelle laden, Cloud-Keys per DPAPI speichern.
- **Voice & Audio:** Whisper-/Sherpa-Backend, Silero-VAD, Threads, TTS-Test und Modell-Downloads.
- **Safety & Speed:** Eingabegeschwindigkeit, Turn-/Aktionsgrenzen, Temperatur, Cloud-Screenshot-Gate, Fast Path, MCP.
- **Custom Instructions:** Präferenzen für den Agenten – ausdrücklich kein Safety-Bypass.
- **Session-History:** letzte 50 Aufgaben mit Dauer, Schritten, Outcome und optionalen Kosten, komplett löschbar.
- **Privacy:** Datenpfade, Gates, History-Löschung.

Modelle liegen unter `%LOCALAPPDATA%\OpenDive\models`, API-Keys ausschließlich DPAPI-verschlüsselt in `%LOCALAPPDATA%\OpenDive\secrets.dat`. Details: [docs/VOICE.md](docs/VOICE.md), [docs/AGENT.md](docs/AGENT.md).

## CLI

```text
OpenDive.exe [--show-pill] [--show-settings] [--onboarding]
             [--self-test]
             [--diagnostics observation --output <dir>]
             [--diagnostics voice --seconds <n> --output <file>]
             [--snapshot pill|settings|overlay --output <dir>]
             [--overlay-demo]
             [--testbench]
             [--mcp]
```

- `--mcp` startet den stdio-MCP-Server ohne Tray/Pill. Er ist auch über das Setting „MCP-Server aktivieren“ verfügbar, wenn der Prozess mit umgeleitetem stdin gestartet wird.
- `--self-test` prüft die komplette DI-Komposition (Bericht unter `%TEMP%\OpenDive-self-test.txt`).
- `--diagnostics voice` testet Mikrofon und VAD ohne Modell.
- `--snapshot` rendert Design-Snapshots ohne Bildschirmüberdeckung.

## Privacy & Safety

- Keine Telemetrie, kein Analytics, kein stiller Cloud-Fallback.
- Screenshots an Cloud-Provider nur nach expliziter Einstellung; geheimnisähnliche UIA-Werte werden vorher redigiert.
- Mikrofon-Audio wird nie gespeichert oder hochgeladen; Transkription läuft lokal.
- Kritische Aktionen erfordern Bestätigung; Timeout bedeutet Ablehnung.
- MCP-Aktionen erfordern eine Einzelbestätigung.

Mehr: [docs/PRIVACY.md](docs/PRIVACY.md), [docs/SAFETY.md](docs/SAFETY.md), [SECURITY.md](SECURITY.md).

## Projektstruktur

```text
src/
  OpenDive.App          WPF-Hülle, Tray, Pill, Control Center, Onboarding, MCP
  OpenDive.Core         Domänenmodelle, Interfaces, reine Logik
  OpenDive.Platform     Windows-Integration, Persistenz, Session-History
  OpenDive.Perception   Screen Capture und UI Automation
  OpenDive.Automation   Input-Engine und Safety-Gates
  OpenDive.Overlay      Transparentes Multi-Monitor-Overlay
  OpenDive.Agent        Vision-Agent-Loop und Provider
  OpenDive.Voice        WASAPI, VAD, Whisper/Sherpa, Barge-in, TTS
tests/                  Unit-Tests je Modul
docs/                   Architektur, Safety, Privacy, Design-Referenzen
scripts/                Build, Test, Publish, Release, Icon
installer/              Inno-Setup-Skript
.github/workflows/      CI und Release
```

## Entwicklung & Release

```powershell
./scripts/build.ps1
./scripts/test.ps1
./scripts/publish.ps1 -SelfContained        # artifacts/publish + ZIP
./scripts/release.ps1 -Version 0.1.0         # Tests, Publish, Installer, optional Tag
```

Der Installer benötigt [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`). Die Installation läuft per-user ohne Admin-Rechte nach `%LOCALAPPDATA%\Programs\OpenDive`.

CI (`.github/workflows/ci.yml`) baut und testet jeden Push; `release.yml` erzeugt bei einem `v*`-Tag ZIP und Installer und hängt sie an das GitHub-Release.

## Roadmap

| Phase | Inhalt | Status |
|---|---|---|
| 1 | Fundament, Tray, Pill, Hotkey, Settings, Single-Instance | umgesetzt |
| 2 | High-Speed Screen Capture und UI-Automation-Parser | umgesetzt |
| 3 | Input-Engine, Safety-Gates, Kill-Switch | umgesetzt |
| 4 | Transparentes Multi-Monitor-Annotations-Overlay | umgesetzt |
| 5 | LLM-Vision-Agent-Loop, Provider, DPAPI | umgesetzt |
| 6 | Lokale Voice-Steuerung, VAD, Whisper, Live-Interrupts | umgesetzt |
| 7 | Settings-UI, Onboarding, History, MCP, CI/CD, Installer | umgesetzt |

Die erweiterte Spezifikation steht in [docs/FEATURE-SPEC-AND-ROADMAP.md](docs/FEATURE-SPEC-AND-ROADMAP.md).

## Lizenz

MIT – siehe [LICENSE](LICENSE).

OpenDive ist ein unabhängiges Projekt. Es steht in keiner Verbindung zu OpenAI und übernimmt keine proprietären Inhalte oder Assets von Skydive.
