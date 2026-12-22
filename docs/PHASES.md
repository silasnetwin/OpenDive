# Phasen

Jede Phase endet mit einem kompilierbaren, testbaren Stand und einem Commit.

| Phase | Ziel | Status |
|---|---|---|
| 1 | Solution, Repo, Tray-App, Floating Pill, Hotkey, Settings, Single-Instance | **umgesetzt** |
| 2 | High-Speed Screen Capture (DXGI) + UI-Automation-Parser + Observation | **umgesetzt** |
| 3 | Input-Engine (`SendInput`), Safety-Gates, `Esc Esc`-Kill-Switch | geplant |
| 4 | Transparentes Multi-Monitor-Annotations-Overlay | geplant |
| 5 | LLM-Vision-Agent-Loop, Ollama + Cloud-Provider, DPAPI-Secrets | geplant |
| 6 | Lokale Voice-Steuerung: Whisper, VAD, Barge-In | geplant |
| 7 | Settings-UI, Custom Instructions, Testhärtung, CI/CD, Installer | geplant |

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

- `SendInput` mit markierten Events
- UIA-Aktionen und physischer Fallback
- human-like Mausbewegung mit Geschwindigkeitsprofilen
- Low-Level-Hooks und Pause bei echter Nutzereingabe
- Risikoklassifizierung, Confirmation Gates, Kill-Switch
- Testbench für interaktive Prüfungen

## Phase 4 – Overlay

- ein klickdurchlässiges Overlay-Fenster pro Monitor
- gemischte DPI, negative Ursprünge
- Zielrahmen, Pfeile, Labels, Status und Ripple
- Lifecycle bei Monitorwechsel, Lock und Secure Desktop

## Phase 5 – Agent

- Provider-Abstraktion für Ollama, OpenAI, Anthropic, Gemini, OpenRouter und Custom
- DPAPI-Secret-Store
- strukturiertes Aktionsschema und Validator
- Agent-Loop mit Verifikation, Stuck-Detection und History-Kompression
- Prompt-Injection-Defenses und Cloud-Redaction

## Phase 6 – Voice

- WASAPI-Capture, VAD, Whisper.cpp
- finale und partielle Transkripte
- Barge-In mit sofortiger Pause
- optionale lokale TTS
- Echo-Guard und Push-to-Talk-Fallback

## Phase 7 – Release

- vollständige Settings-UI und Custom Instructions
- Onboarding und Privacy-/Safety-Seiten
- Testhärtung und Snapshots
- GitHub Actions CI/CD
- per-user Inno-Setup-Installer und Single-File-Release
- Release-Dokumentation und frische-VM-Testmatrix
