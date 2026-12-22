# Agent

Phase 5 verbindet Wahrnehmung, Safety und Automation zu einer modellgetriebenen Session. Der Agent schlägt strukturierte Aktionsbündel vor; die deterministische Policy, der Executor und der Outcome-Verifier entscheiden, was tatsächlich passiert und ob eine Aufgabe als erledigt gilt.

## Komponenten

| Komponente | Datei | Aufgabe |
|---|---|---|
| `AgentLoop` | `OpenDive.Agent/Loop` | Ein Turn: beobachten → prompten → entscheiden → ausführen → verifizieren |
| `AgentContext` | `OpenDive.Core/Agent` | Session-Gedächtnis über Barge-ins, Provider-Wechsel und viele Schritte hinweg |
| `AgentPromptBuilder` | `OpenDive.Agent/Prompting` | Provider-neutraler Prompt mit klar delimitierten, untrusted Bildschirmdaten |
| `AgentDecisionParser` | `OpenDive.Agent/Decisions` | JSON → validierte Domänenaktionen; unbekannte Ziel-IDs sind harte Fehler |
| `OutcomeVerifier` | `OpenDive.Agent/Verification` | Deterministische Endbedingungsprüfung (UIA, Fenster, Text, Bild-Diff, Sequenz) |
| `ProviderFactory` | `OpenDive.Agent/Providers` | Wählt den konfigurierten Provider und injiziert DPAPI-Keys |
| `DpapiSecretStore` | `OpenDive.Agent/Secrets` | Verschlüsselte Key-Ablage in `secrets.dat` |
| `FastCommandParser` / `FastCommandHandler` | `OpenDive.Agent/FastPath` | Zero-LLM-Schnellbefehle für eindeutige lokale Aktionen |
| `AgentRuntimeService` | `OpenDive.App/Services` | App-Verdrahtung: Start/Stop, Provider, Hooks, Statusstream zur Pill |

## Ablauf einer Session

1. Die Pill übergibt Ziel und Companion Mode an `AgentRuntimeService`.
2. Der RuntimeService wählt den Provider, setzt `ExecutionController` zurück und startet den `AgentLoop` auf einem Hintergrund-Task.
3. Jeder Turn erfasst eine `ScreenObservation` (Screenshot + UIA-Digest des aktiven Fensters).
4. Das Modell liefert genau ein JSON-Objekt: Zusammenfassung, optionale Aktionsliste, optionale Verifikationsspezifikation, Memory, Frage oder `done`.
5. Das Aktionsbündel wird als `ActionSequence` ausgeführt. Vor jedem Zielschritt läuft eine frische Zielauflösung; verschwundene, mehrdeutige oder fremde Ziele brechen die Sequenz ab.
6. `done=true` nach Aktionen wird nur akzeptiert, wenn eine Verifikation die Endbedingung bestätigt. Fehlschläge gehen als Korrekturkontext in den nächsten Turn.
7. Stopp, doppeltes Esc, Nutzereingabe oder Abbruch beenden die Schleife an einer sicheren Aktionsgrenze.

## Companion Modes

| Modus | Eingaben | Verhalten |
|---|---|---|
| Drive | physisch + UIA | volle Steuerung mit Safety-Gates |
| Dry Run | keine | Sequenz wird validiert und im Overlay als Vorschau gezeigt |
| Background | nur UIA | zielt auf das gebundene Fenster, stiehlt keinen Fokus |
| Guide | keine | Overlay-Hinweise, der Mensch führt aus |

## Provider

Lokal-First:

- **Ollama** (`http://localhost:11434`): `/api/chat` mit Bildanhängen; Modell-Discovery über `/api/tags`.
- **Custom OpenAI-kompatibel**: LM Studio, llama.cpp-Server oder andere lokale Endpoints.

Optional (nur nach bewusster Konfiguration):

- OpenAI, Anthropic, Google Gemini, OpenRouter, Custom Endpoint.
- **Codex CLI**: bindet ein lokal installiertes `codex` als textuellen Provider an das bestehende ChatGPT-Abo. Der Adapter ist text-only; der UIA-Digest ersetzt die Bilder.

API-Keys liegen ausschließlich DPAPI-geschützt in `%LOCALAPPDATA%\OpenDive\secrets.dat`. Sie werden nie in `settings.json`, Logs oder Fehlermeldungen geschrieben. `settings.json` enthält nur Provider-Auswahl, Modellnamen und URLs.

### Cloud-Grenzen

- Screenshots gehen nur an Cloud-Provider, wenn „Screenshots an Cloud-Provider senden" aktiviert ist. Standard ist aus.
- Bei nicht-lokalen Providern werden geheimnisähnliche UIA-Werte vor dem Versand über `SecretRedactor` maskiert.
- Passwortfelder werden grundsätzlich nie ausgelesen.
- Es gibt keinen stillen Provider-Wechsel und keinen stillen Cloud-Fallback.

## Zero-LLM Fast Path

Eindeutige lokale Befehle laufen ohne Modellaufruf (< 50 ms Ziel):

- App-Starts: „Öffne Firefox", „Starte Explorer", „Öffne Taschenrechner" – inklusive unscharfer Suche; mehrdeutige Namen werden zurückgefragt statt geraten.
- Navigation: „Scrolle runter/hoch", „Drücke Enter/Escape/Leertaste", „Nächster Tab", „Fenster minimieren/maximieren".

Unbekannte oder mehrdeutige Befehle fallen bewusst an das Modell zurück. Der Fast Path ist in den Einstellungen abschaltbar.

## Outcome Verification

Der Verifier kennt folgende Endbedingungen:

- `UiTreeChanged` – UIA-Fingerprint hat sich geändert.
- `ForegroundWindowChanged` – anderes Vordergrundfenster.
- `ElementValue` – Zielwert entspricht dem erwarteten Wert (niemals bei Passwortfeldern).
- `TextAppears` – erwarteter Text ist neu hinzugekommen.
- `VisualChanged` – mindestens ein Monitorbild unterscheidet sich.
- `ActionSequenceChanged` – mindestens ein Sequenzschritt wurde abgeschlossen.

Der Loop pollt bis zum Timeout. Nach drei fehlgeschlagenen Verifikationen endet die Session als `Unverified`, nicht als Erfolg.

## Aktionsbündel und Kontext

- Ein Turn darf mehrere abhängige Schritte enthalten (z. B. Fokus → Text → Enter).
- Jeder Einzelschritt wird vor Ausführung erneut validiert; veraltete Koordinaten werden nie blind wiederverwendet.
- `AgentContext` behält Original-Ziel, aktive Anweisung, Memory und abgeschlossene Schritte. Barge-in ändert nur die aktive Anweisung.
- Ein Provider-Wechsel während einer Session setzt den Kontext nicht zurück.
- Wiederholen sich identische Entscheidungen dreimal, gilt die Session als festgefahren und endet.

## Eingabe-Hooks und Kill-Switch

Während einer Session sind die globalen Hooks scharf:

- Echte Nutzereingabe pausiert den Agenten an der nächsten sicheren Grenze.
- Doppeltes `Esc` innerhalb von 600 ms löst den Not-Aus aus und cancelt die Session.
- Die Pill bietet zusätzlich Pause/Fortsetzen und Stopp.
- Injizierte Agenten-Eingaben tragen die OpenDive-Markierung und zählen nicht als Nutzereingabe.

## Pill

Die Floating Pill ist eine nicht fokussierende Topmost-Leiste im Liquid-Glass-Stil: dunkles Rauchglas, feine Lichtkante, weiche Schatten, kompakte Rundung. Sie bündelt:

- Zieleingabe (Enter startet, Enter während einer Session sendet einen Barge-in),
- Companion-Mode-Chips (während einer Session gesperrt),
- Agenten-Status mit Schrittnummer und farbigem Zustand,
- Bestätigungs-Gate-Anzeige (`PRÜFEN`) und Pause-/Stopp-Bedienung.

Sie wird beim Öffnen nicht aktiviert (`ShowActivated=False`); Fokus erhält sie nur durch Klick oder den globalen Hotkey.

## Tests und Diagnose

- Unit-Tests: Prompt-Injection-Delimitierung, Passwort-Maskierung, JSON-Parser, Fast-Path-Parser, App-Katalog, Outcome-Verifier, Provider-Payloads, Codex-Adapter, DPAPI-Roundtrip und Loop-Zustandsmaschine.
- `--self-test`: prüft DI-Komposition, Secret-Store-Roundtrip und die Pill-Verdrahtung.
- `--snapshot pill --output <dir>`: rendert Idle-, Running- und Confirmation-Zustand über dunklem und hellem Hintergrund als PNG.
- `--snapshot overlay`: bestehende Overlay-Szenen.

## Grenzen

- Die Provider-Adapter sind unit-getestet, aber echte Modellqualität hängt vom gewählten Vision-Modell ab.
- Codex CLI ist text-only.
- Realtime-Streaming (Gemini Live / OpenAI Realtime) und ein lokaler MCP-Server sind optionale 1.x-Erweiterungen und noch nicht umgesetzt.
- Voice (Phase 6) ist noch ein Platzhalter in der Pill.
