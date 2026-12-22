# Architektur

## Zielbild

OpenDive ist ein modularer Monolith: eine native WPF-Desktop-App mit klar getrennten Modulen für Wahrnehmung, Aktion, Safety, Overlay, Agent und Voice. Die Module kommunizieren über kleine Interfaces und unveränderliche Datensätze aus `OpenDive.Core`, nicht über globale Zustände.

Die Architektur ist bewusst lokal-first. Externe Provider sind austauschbare Adapter; Safety und Abbruchpfade hängen nicht von ihnen ab.

## Module

| Projekt | Verantwortung | Abhängigkeiten |
|---|---|---|
| `OpenDive.Core` | Domänenmodelle, Interfaces, reine Logik, Zustandsautomaten | – |
| `OpenDive.Platform` | Windows-Integration, Pfade, Persistenz, Single-Instance | Core |
| `OpenDive.Perception` | Screen Capture, UIA-Parser, Observation | Core, Platform |
| `OpenDive.Automation` | Input, UIA-Aktionen, Safety-Policy, Hooks | Core, Platform |
| `OpenDive.Overlay` | Transparente Multi-Monitor-Annotationen | Core, Platform |
| `OpenDive.Agent` | Provider, Prompting, Agent-Loop, Verifikation | Core, Platform |
| `OpenDive.Voice` | Audio, VAD, Whisper, Barge-In | Core, Platform |
| `OpenDive.App` | WPF-Komposition, Tray, Pill, Settings, UI-Services | alle |

`OpenDive.Core` referenziert weder WPF noch Win32. Windows-spezifische Details bleiben in `OpenDive.Platform` oder dem jeweiligen Feature-Modul.

## Perception (Phase 2)

- **Capture:** Pro Monitor eine DXGI-Desktop-Duplication-Session. Der Frame wird in eine Staging-Textur kopiert, gemappt und als BGRA-Puffer mit Stride übernommen. Dirty- und Move-Rects werden vor `ReleaseFrame` ausgelesen.
- **Fallback:** Wenn Duplication nicht verfügbar ist (RDP, geschützte Inhalte, Sonderfälle), erfasst BitBlt den Monitor über GDI. Der Frame wird als `UsedFallback` markiert.
- **Frame-Broker:** hält nur den neuesten Frame je Monitor. Langsame Konsumenten verpassen Frames statt eine Queue anwachsen zu lassen.
- **UI Automation:** alle UIA-Aufrufe laufen seriell auf einem dedizierten MTA-Thread. Der Parser startet am Vordergrundfenster, nutzt den Control View Walker, begrenzt Tiefe/Knoten, prüft eine Deadline zwischen Knoten und gibt bei Problemen einen Teilbaum mit Flags zurück.
- **Stabile IDs:** Elemente erhalten pro Observation IDs wie `e0007`; Kinder verweisen über `ParentId` auf den nächsten eingefügten Vorfahren.
- **Privacy:** `IsPassword`-Elemente liefern `Value = null`. Werte werden niemals für Passwortfelder gelesen.
- **Observation:** kombiniert UIA-Baum, Monitorbilder, Cursorposition, Monitor-Metadaten und Warnungen. Bilder werden skalierbar als PNG/JPEG kodiert.
- **Diagnose:** `--diagnostics observation --output <dir>` schreibt Metadaten-JSON, UIA-JSON/-Text und PNGs. Die Dateien enthalten Bildschirminhalt und sind sensibel.

## Automation und Safety (Phase 3)

- **Action-Sequenzen:** Ein Modell-Turn kann mehrere zusammengehörige Schritte liefern. Der Executor arbeitet sie ohne Screenshot-Roundtrip ab.
- **Ziel-Revalidierung:** Vor jedem Schritt mit UIA-Ziel wird das gespeicherte Element gegen einen frischen Snapshot aufgelöst. Alte Koordinaten werden nie blind wiederverwendet; `Missing`, `Ambiguous` oder `InvalidWindow` brechen die Sequenz ab.
- **Semantische Aktionen:** Focus, Invoke, SetValue, Toggle und Select laufen über UIA. Physische Klicks sind Fallback bzw. Drive-Mode-Aktion.
- **Companion Modes:**
  - `Drive`: volle Eingabe mit Safety-Gates.
  - `DryRun`: validieren und simulieren, keine Eingabe.
  - `Background`: nur UIA auf ein Ziel-Fenster, kein Fokusdiebstahl, keine physische Eingabe.
  - `Guide`: nur Annotations-/Hinweis-Events, keine Eingabe.
- **Input:** `SendInput` markiert jedes Event über `dwExtraInfo`. Mauspfade sind eased und optional gekrümmt; Profile steuern nur die Bewegung, nie die Safety.
- **Hooks:** Low-Level-Keyboard-/Mouse-Hooks laufen auf einem eigenen Message-Loop. Nur OpenDive-markierte Events werden ignoriert; alles andere zählt als Nutzereingabe.
- **Pause/Kill:** `ExecutionController` stellt Pause, Resume und Emergency-Stop bereit. Doppeltes Esc, Stopp-Button oder künftige globale Not-Aus-Hotkeys canceln die Session.
- **Bestätigung:** Kritische Aktionen öffnen einen modalen, default-deny-Dialog mit Risiko, Ziel und 30-Sekunden-Limit.
- **Settle-Grenze:** `SendInput` queued Events nur. Zwischen abhängigen Schritten gibt es ein konfigurierbares Intervall, damit die Ziel-App die Eingaben verarbeitet.
- **Testbench:** `--testbench` demonstriert Drive, Dry Run, Background und Guide mit Sandbox-Textfeld, Zähler, Pause, Resume und Not-Aus.

## Overlay (Phase 4)

- **Ein Fenster pro Monitor:** `OverlayWindow` ist topmost, `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE` und `WS_EX_TOOLWINDOW`. Es stiehlt keinen Fokus und blockiert keine Eingabe.
- **Physisch positionieren:** `SetWindowPos` setzt Größe und Lage in Bildschirmpixeln; der WPF-Inhalt rechnet über die Monitor-DPI in DIPs.
- **Projektion:** `OverlayLayoutEngine` filtert Annotationen pro Monitor und wandelt physische Koordinaten in lokale DIPs.
- **Szenen:** `OverlayScene` enthält Dimming, Zielrahmen, Step-Badges, Pfeile, Labels, Status-/Instruction-Karten, Fortschritt und Ripples.
- **Companion Modes:**
  - Dry Run zeigt alle geplanten Ziele als Kette, aktive Schritte hervorgehoben.
  - Guide zeigt einen Schritt mit Fortschritt, Pfeil und Nutzerhinweis; `GuideOverlayController` hält jeden Hinweis lesbar lange sichtbar.
  - Drive/Background zeigen Status und Zielrahmen der laufenden Aktion.
- **Rendering:** Live-Canvas und Snapshot-Renderer teilen `OverlayDrawing`, damit visuelle Tests aussagekräftig bleiben.
- **Lifecycle:** `OverlayService` synchronisiert Fenster mit dem Monitor-Layout, prüft den Secure Desktop und versteckt sich bei UAC/Lock.
- **Keine Interaktion:** Das Overlay ist reine Anzeige. Bestätigungen bleiben in der Pill bzw. im Confirmation-Window.

## Agent (Phase 5)

- **Provider:** `IVisionLanguageProvider` ist die einzige Modell-Schnittstelle. Adapter für Ollama, OpenAI-kompatible Endpoints, Anthropic, Gemini und die Codex CLI übersetzen denselben `ProviderRequest` in ihre jeweiligen Payloads. Bilder werden nur an den letzten User-Turn angehängt.
- **Secrets:** `DpapiSecretStore` verschlüsselt API-Keys mit DPAPI (CurrentUser) in `secrets.dat`. Der Store ist die einzige Quelle für Keys; Settings enthalten keine Secrets.
- **Loop:** `AgentLoop` hält eine Session über viele Turns. Ein Turn ist Beobachten → Prompt bauen → Modell → Decision parsen → Sequenz ausführen → verifizieren. `done=true` nach Aktionen wird ohne bestätigte Verifikation abgelehnt.
- **Kontext:** `AgentContext` speichert Original-Ziel, aktive Anweisung, Memory und abgeschlossene Schritte. Das Prompt-Fenster zeigt die letzten acht Schritte; Memory ist begrenzt und case-insensitiv.
- **Entscheidungen:** Der Parser akzeptiert nur das dokumentierte JSON-Schema. Ziel-IDs müssen im aktuellen UIA-Digest existieren; Aktionen werden über `AutomationAction.Validate` geprüft.
- **Verifikation:** `OutcomeVerifier` prüft UIA-Diff, Fensterwechsel, Elementwert, neu erschienenen Text, Monitor-Diff oder abgeschlossene Sequenz. Der Loop pollt bis zum Timeout und beendet nach drei Fehlschlägen als `Unverified`.
- **Fast Path:** Eindeutige lokale Befehle werden ohne Modell ausgeführt. Mehrdeutige App-Namen werden zurückgefragt, unbekannte Befehle fallen an das Modell.
- **Privacy-Gate:** Bei nicht-lokalen Providern werden Screenshots nur mit `AllowCloudScreenshots` gesendet und geheimnisähnliche UIA-Werte vorher redigiert.
- **Runtime:** `AgentRuntimeService` in `OpenDive.App` startet genau eine Session, verbindet Statusereignisse mit der Pill, schaltet die Input-Hooks scharf und setzt bei Pause/Stopp die `ExecutionController`-Zustände.

## Voice (Phase 6)

- **Capture:** NAudio/`WasapiCapture` liest das Mikrofon im Mix-Format. `PcmDecoder` mischt auf mono, `StreamingResampler` bringt blockweise auf 16 kHz mit erhaltenem Interpolationszustand.
- **Analyse:** `SpectrumAnalyzer` (eigene FFT) liefert 18 log-spaced Bänder für die Pill-Wellenform; `AudioLevelMeter` liefert RMS/Peak.
- **VAD:** Silero über sherpa-onnx, wenn `silero_vad.onnx` vorhanden und die Native-Runtime verfügbar ist; sonst Energy-VAD mit adaptivem Noise-Floor.
- **Segmentierung:** `VadSegmenter` puffert Pre-Roll, bestätigt Speech-Onset, beendet nach Hangover, begrenzt die Max-Länge und liefert komplette Utterances.
- **Transkription:** Whisper.net (ggml) oder optional Sherpa-ONNX (Parakeet TDT). Beide laden Modelle lazy aus dem Models-Ordner und melden fehlende Dateien statt zu crashen.
- **Routing:** `VoiceRuntimeService` (App) speist Transkripte in den `IntentBuffer`. Läuft ein Agent, geht das Transkript als Barge-in an ihn; sonst in die Pill-Eingabe.
- **Barge-in:** Der erste Speech-Window pausiert die Ausführung sofort und stoppt TTS. `EchoGuard` verwirft anschließend Transkripte, die der eigenen Ausgabe entsprechen, und hebt die Pause wieder auf.
- **TTS:** optional Windows SAPI (`System.Speech`), sofort abbrechbar.
- **Pill:** 18-Balken-Wellenform, Mikrofon-Toggle und das inline Safety Confirmation Gate; die Design-Referenzen aus Stitch liegen unter `docs/design-reference/`.

## Threading

- **UI-Thread (STA):** WPF-Fenster, Commands, Overlay-Erzeugung, Bestätigungsdialoge.
- **UIA-Worker (MTA):** eigener Thread für UI Anonymous Automation; Aufrufe können in fremden Apps blockieren.
- **Capture:** DXGI und Bildverarbeitung laufen nicht auf dem UI-Thread; der Frame-Broker hält nur den neuesten Frame.
- **Input-Hooks:** eigener Thread mit Message-Loop; der Hook gibt Eingaben immer weiter und blockiert nicht.
- **Audio:** WASAPI-Capture und VAD getrennt von UI und Agent.
- **Agent/Provider:** asynchron, vollständig abbrechbar über `CancellationToken`.

Gemeinsame Regel: kein blockierender Aufruf auf dem UI-Thread, keine unbegrenzten Queues, jeder Hintergrunddienst hat einen definierten Shutdown.

## Datenfluss

1. Die Pill nimmt Ziel oder Spracheingabe entgegen.
2. Der Agent fordert eine `ScreenObservation` an.
3. Perception kombiniert Screenshot und UIA-Digest.
4. Der Provider liefert genau eine validierte Aktion.
5. Die Safety-Policy klassifiziert und bestätigt oder blockiert.
6. Automation führt die Aktion aus und meldet Fortschritt an das Overlay.
7. Der Agent verifiziert die Änderung und beginnt den nächsten Schritt.
8. Kill-Switch, Nutzereingabe oder Abbruch beenden die Schleife an einer sicheren Aktionsgrenze.

## Persistenz

`%LOCALAPPDATA%\OpenDive\`:

- `settings.json` – versioniert, ohne Secrets
- `secrets.dat` – DPAPI-geschützte Provider-Keys (Phase 5)
- `logs\` – rotierte, redigierte Logs
- `models\` – lokale Whisper-/VAD-Modelle (nicht im Repo)
- `cache\`, optional `sessions\`

Schreibvorgänge auf Settings erfolgen atomar über eine temporäre Datei und anschließendes Ersetzen. Fehlerhafte Settings führen zu Defaults mit Warnung, nicht zu einem Startabbruch.

## Koordinaten und DPI

Windows liefert physische Pixel. WPF rechnet in DIPs. OpenDive hält beide Welten getrennt:

- Monitor-/Fenstergeometrie und `SetWindowPos` arbeiten in physischen Pixeln.
- WPF-Inhalte, Pill-Größe und Overlay-Zeichnung werden pro Monitor skaliert.
- Per-Monitor-V2 ist im Manifest gesetzt.
- Negative Monitor-Ursprünge und gemischte Skalierung sind normale Fälle, keine Sonderfälle.

## Fehlerbehandlung

- Ungültige Modellausgabe: ein Reparatur-Versuch, danach pausieren und fragen.
- Blockierende UIA-App: Timeout, Teilbaum zurückgeben, degradierten Zustand markieren.
- Provider-/Netzwerkfehler: sichtbarer Fehler, kein stiller Provider-Wechsel.
- Unerwartete UI-Ausnahme: loggen, Nutzer informieren, geordnet beenden.
- Abbruch: Tasten und Maustasten freigeben, Overlay ausblenden, Zustand zurücksetzen.

## Tests

- Unit-Tests für reine Logik und Zustandsautomaten.
- Interaktive Tests für echte Maus/Tastatur, Multi-Monitor, Mikrofon und Provider.
- Snapshot-Ausgaben für Pill, Settings und Overlay-Szenen.
- `--self-test` prüft die Verdrahtung der App.
- `--diagnostics` (ab Phase 2) exportiert Observation, UIA-Baum und Capture-Frames.

## Erweiterungspunkte

Neue Provider implementieren `IVisionLanguageProvider` (Phase 5). Neue Capture-Backends bleiben hinter dem Capture-Interface. Safety-Regeln werden als deterministische Policy erweitert, nie als Modell-Prompt. Voice-Engines bleiben hinter VAD-/Transcriber-Interfaces austauschbar.
