# Overlay

Phase 4 liefert ein transparentes Annotations-Overlay über allen Monitoren. Es zeigt, was OpenDive plant, sieht oder tut – ohne den Nutzer bei der Eingabe zu blockieren.

## Architektur

| Komponente | Aufgabe |
|---|---|
| `OverlayScene` / `OverlayAnnotation` | reine Szenenbeschreibung in physischen Bildschirmkoordinaten |
| `OverlayLayoutEngine` | Clipping pro Monitor und Umrechnung in lokale DIPs |
| `OverlayDrawing` | gemeinsamer WPF-Renderer für Live und Snapshot |
| `OverlayCanvas` | zeichnet die projizierte Szene eines Monitors |
| `OverlayWindow` | klickdurchlässiges Topmost-Fenster pro Monitor |
| `OverlayService` | Fenster-Lifecycle, Display-Sync, Secure-Desktop-Schutz |
| `OverlaySceneBuilder` | DryRun-, Guide-, Action- und Confirmation-Szenen |
| `GuideOverlayController` | lesbare Taktung der Guide-Schritte |
| `OverlayActionObserver` | Brücke von Action-Events zu Szenen |
| `OverlaySnapshotRenderer` | Offscreen-PNG mit demselben Renderer |

## Fenster und Koordinaten

- Ein Fenster pro Monitor, `WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`.
- `ShowActivated=false`, kein Taskbar- oder Alt-Tab-Eintrag.
- `SetWindowPos` positioniert in physischen Pixeln über `MonitorLayout.Bounds`.
- Der WPF-Inhalt rechnet intern in DIPs; `OverlayLayoutEngine` übernimmt die Umrechnung mit der Monitor-DPI.
- Negative Ursprünge (Monitor links oder über dem primären) sind normale Fälle.
- Das Overlay wird bei UAC/Lock über den Secure-Desktop-Check ausgeblendet.

## Szenenmodell

`OverlayAnnotation` unterstützt:

- `Dim` – dezentes Abdunkeln des Kontexts,
- `TargetFrame` – Zielrahmen mit Puls und Corner-Brackets,
- `StepBadge` – nummerierter Schritt,
- `Arrow` – gekrümmter Pfeil zwischen Zielen oder von einer Karte zum Ziel,
- `Label` – kleine Erklärkarte,
- `InstructionCard` – Hauptanweisung mit Fortschritt,
- `StatusCard` – kompakter Status,
- `ClickRipple` – animierter Klick-Hinweis,
- `CursorGhost` – optionale Cursor-Markierung.

Tone-Farben: Accent (Cyan), Info (Blau), Success (Grün), Warning (Gelb), Danger (Rot), Muted (Grau).

## Dry Run – Sequenzvorschau

`BuildDryRunPreview` zeigt:

- eine Statuskarte oben mit Sequenzziel, aktiver Schrittnummer und Fortschritt,
- **alle** Ziele der Sequenz als Rahmen,
- nummerierte Badges in Planreihenfolge,
- verbundene Pfeile zwischen den Zielen,
- den aktiven Schritt in Accent und mit Puls,
- zukünftige Schritte gedimmt,
- eine Instruction-Card unten mit Beschreibung und erwartetem Ergebnis,
- keinerlei Eingabe.

Das Overlay blendet sich nach Abschluss der Vorschau zeitverzögert aus.

## Guide – Schritt-für-Schritt für den Nutzer

`BuildGuideStep` zeigt:

- die Instruction-Card oben mit „Schritt n/m“, Fortschrittsbalken, Beschreibung und erwartetem Ergebnis,
- den Zielrahmen mit Puls und Step-Badge,
- einen Pfeil von der Karte zum Ziel,
- einen Hinweis unten: OpenDive führt nur visuell, der Nutzer macht den Schritt,
- optional „Enter: weiter · Esc: abbrechen“ als Vorbereitung für die spätere Eingabe.

`GuideOverlayController` hält jeden Schritt mindestens eine konfigurierbare Dwell-Zeit sichtbar. Der Action-Executor kann seine Guide-Schritte sofort abschließen; die Anzeige bleibt trotzdem lesbar. Eine spätere Pill-Aktion kann statt des Timers `Advance` auslösen.

## Drive / Background / Confirmation

- Drive/Background: Statuskarte, Zielrahmen, Pfeil und optional Ripple nach einer abgeschlossenen Aktion.
- Confirmation: Zielrahmen in Danger, Erklärung und Hinweis auf die Bestätigung in der Pill.
- Das Overlay ist nie die interaktive Bestätigungsfläche.

## Rendering

- `DrawingVisual`/`DrawingContext` über `OverlayCanvas.OnRender`.
- Animationen laufen nur, wenn die Szene animierte Elemente enthält (Puls, Ripple, Pfeil-Wobble).
- `DispatcherTimer` mit ~30 FPS pro Monitor; Stopp bei statischer Szene.
- Text über `FormattedText` mit Ellipsis und begrenzter Zeilenzahl.
- Karten, Badges, Rahmen und Pfeile werden in DIPs gezeichnet.

## Snapshots und Demo

```powershell
# Synthetische PNGs für DryRun, Guide und Action
dotnet run --project src/OpenDive.App -c Release -- --snapshot overlay --output "$env:TEMP\OpenDive-overlay"

# kurze Live-Demo über alle Monitore
dotnet run --project src/OpenDive.App -c Release -- --overlay-demo

# Testbench mit optionalem Overlay
dotnet run --project src/OpenDive.App -c Release -- --testbench
```

## Bewusste Grenzen

- Klickdurchlässige Overlays sind keine Eingabefläche.
- Secure Desktop kann nicht überlagert werden.
- Fullscreen-Exclusive-Anwendungen und einige geschützte Oberflächen können Topmost-Overlays verdecken.
- Sehr große UIA-Bäume und Textmengen werden kartenseitig gekürzt.
- Guide-Taktung ist in Phase 4 timerbasiert; die endgültige nutzergesteuerte Taktung kommt mit der Agenten-/Pill-Integration.
- Das Overlay verifiziert keine Aktion; das bleibt Aufgabe des Agenten-Loops.
