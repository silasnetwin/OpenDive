# Phasen

Jede Phase endet mit einem kompilierbaren, testbaren Stand und einem Commit.

| Phase | Ziel | Status |
|---|---|---|
| 1 | Solution, Repo, Tray-App, Floating Pill, Hotkey, Settings, Single-Instance | **umgesetzt** |
| 2 | High-Speed Screen Capture (DXGI) + UI-Automation-Parser + Observation | **umgesetzt** |
| 3 | Input-Engine (`SendInput`), Safety-Gates, `Esc Esc`-Kill-Switch | **umgesetzt** |
| 4 | Transparentes Multi-Monitor-Annotations-Overlay | **umgesetzt** |
| 5 | LLM-Vision-Agent-Loop, Ollama + Cloud-Provider, DPAPI-Secrets | **umgesetzt** |
| 6 | Lokale Voice-Steuerung: Whisper, VAD, Barge-In | **umgesetzt** |
| 7 | Settings-UI, Custom Instructions, Testhärtung, CI/CD, Installer | **umgesetzt** |

## Phase 1 – Fundament

Erreicht:

- `OpenDive.slnx` mit Core, Platform, Perception, Automation, Overlay, Agent, Voice, App und Testprojekten
- zentrale Build- und Paketkonfiguration
- WPF-Tray-App mit Pill, globalem Hotkey und Single-Instance-Aktivierung
- Per-Monitor-V2-Manifest und Monitor-/DPI-Geometrie
- atomare Settings-Persistenz ohne Secrets
- Redaktion für Log-Geheimnisse
- MIT-Lizenz, README, Architektur-, Safety- und Privacy-Dokumentation
- Unit-Tests und `--self-test`

## Phase 2 – Perception

Erreicht:

- DXGI Desktop Duplication pro Monitor mit Dirty-/Move-Rects
- GDI/BitBlt-Fallback, wenn Duplication nicht verfügbar ist
- Frame-Broker ohne Queue-Wachstum (Latest Frame per Monitor)
- UIA-Parser auf eigenem MTA-Worker mit Limits, Deadline und stabilen Element-IDs
- Passwortwerte werden weder gelesen noch serialisiert
- kombinierte `ScreenObservation` aus Screenshot, UIA, Cursor und Monitor-Metadaten
- Diagnose-Modus `--diagnostics observation` für JSON, UIA-Text und PNG pro Monitor
- Unit-Tests für Dirty-Rects, Frame-Broker, UIA-Formatierung und Bildkodierung

## Phase 3 – Automation und Safety

Erreicht:

- Action-Sequenzen mit mehreren Schritten pro Plan statt Screenshot-Pingpong
- Ziel-Revalidierung vor jedem Schritt über `TargetResolver` und frische UIA-Snapshots
- `SendInput` mit markierten Events und human-like Mauspfaden
- semantische UIA-Aktionen (Focus, Invoke, SetValue, Toggle, Select)
- Companion-Mode-Policy: Drive, Dry Run, Background, Guide
- Low-Level-Hooks mit Pause bei echter Nutzereingabe
- Doppel-Esc-Kill-Switch, Stopp-Button und testbare Zeitlogik
- Risikoklassifizierung und Confirmation Gates mit Default Deny
- Input-Settle-Grenzen gegen races zwischen SendInput und UIA
- interaktive Testbench für Drive/Background/Safety

Details: [AUTOMATION.md](AUTOMATION.md).

## Phase 4 – Overlay

Erreicht:

- ein klickdurchlässiges, nicht aktivierendes Topmost-Fenster pro Monitor
- gemischte DPI und negative Monitor-Ursprünge über physische Koordinaten und DIP-Projektion
- Zielrahmen mit Puls, Corner-Brackets, Step-Badges, Pfeilen, Labels, Statuskarten, Fortschritt und Klick-Ripple
- **DryRun:** vollständige Sequenzvorschau mit nummerierten Zielen, verbundenen Pfeilen und hervorgehobenem aktiven Schritt
- **Guide:** Schritt-für-Schritt-Hinweis mit Fortschritt, Pfeil zum Ziel und Nutzertext statt Agenten-Klick
- Drive-/Background-Statusdarstellung sowie Bestätigungs-Highlight
- Lifecycle bei Monitorwechsel, Lock und Secure Desktop
- Snapshot-Renderer mit demselben Zeichencode wie das Live-Overlay
- `--overlay-demo` und `--snapshot overlay`

Details: [OVERLAY.md](OVERLAY.md).

## Phase 5 – Agent

Erreicht:

- Provider-Abstraktion für Ollama (inkl. `/api/tags`-Discovery), OpenAI, Anthropic, Gemini, OpenRouter, Custom OpenAI-kompatibel und Codex CLI
- DPAPI-Secret-Store (`secrets.dat`) und Provider-Konfiguration in den Einstellungen
- strukturiertes Aktionsschema mit Validator; unbekannte Ziel-IDs und ungültige Aktionen werden abgelehnt
- Agent-Loop mit Aktionsbündeln, Ziel-Revalidierung, Verifier-Gate vor `done`, Stuck-Detection, Multi-Step-Kontext und History-Fensterung
- Zero-LLM Fast Path für eindeutige App-Starts, Scrollen, Tasten und Fensteraktionen
- Prompt-Injection-Defenses (delimitierte Untrusted-Daten) und Cloud-Redaction für geheimnisähnliche UIA-Werte
- Local-First-Privacy-Gate: Cloud-Screenshots nur nach expliziter Zustimmung
- Eingabe-Hook-Integration: Pause bei Nutzereingabe, Doppel-Esc-Not-Aus
- Floating Pill im Liquid-Glass-Stil, verdrahtet mit Zieleingabe, Companion Modes, Status und Bestätigungs-Gate
- Snapshot-Modus `--snapshot pill`

Details: [AGENT.md](AGENT.md).

## Phase 6 – Voice

Erreicht:

- WASAPI-Capture über NAudio mit Downmix, blockstabilem Resampling auf 16 kHz und Pegelmessung
- Silero-VAD über sherpa-onnx mit modellfreiem Energy-Fallback
- Utterance-Segmentierung mit Pre-Roll, Speech-Onset, Hangover, Max-Länge und Flush
- lokale Transkription über Whisper.net sowie optional Sherpa-ONNX (Parakeet TDT v3)
- Barge-in-Controller mit sofortiger Pause, TTS-Stopp und `< 200 ms`-Reaktionsnachweis
- Echo-Guard, Intent-Buffer für Multi-Step-Referenzen und Live-Interrupts
- optionale lokale Sprachausgabe über Windows SAPI
- Pill-Integration mit 18-Balken-Wellenform, Mikrofon-Toggle und inline Safety Confirmation Gate
- Stitch-Design-Referenzen, neues App-Icon aus der Brand Identity
- Unit-Tests für Audio-Mathe, VAD, Segmentierung, Interaction und Transkriptions-Verfügbarkeit

Details: [VOICE.md](VOICE.md).

## Phase 7 – Release

Erreicht:

- Control Center im Stitch-Design mit Sidebar für Allgemein, Modelle & Provider, Voice & Audio, Safety & Speed, Custom Instructions, Hotkeys, Privacy, Session-History und Über
- Liquid-Glass-Tray-Flyout mit Companion-Modes und Schnellaktionen
- Erststart-Onboarding mit Provider-Test und Modell-Downloads
- 1-Klick-Modell-Downloader mit Live-Fortschritt und SHA256-Prüfung
- Ollama-Status, Modell-Discovery und Verbindungstest; DPAPI-Cloud-Keys
- Custom Instructions im Agent-Prompt (als Präferenz, nicht als Safety-Bypass)
- Session-History und Benchmarking der letzten 50 Aufgaben inkl. Löschen
- optionaler stdio-MCP-Server (`--mcp`) mit Einzelbestätigung pro Aktion
- GitHub-Actions-Workflows für CI und Release, Publish-/Release-Skripte
- Per-User-Inno-Setup-Installer ohne Admin-Rechte
- README, SECURITY, CONTRIBUTING und THIRD-PARTY-NOTICES aktualisiert
