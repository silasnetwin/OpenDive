# Perception

Phase 2 stellt die Wahrnehmungsschicht bereit: Bildschirm, Accessibility-Baum und kombinierte Observation.

## Komponenten

| Komponente | Datei | Aufgabe |
|---|---|---|
| `DxgiScreenCaptureService` | `src/OpenDive.Perception/Capture` | DXGI Desktop Duplication pro Monitor, Dirty-/Move-Rects, GDI-Fallback |
| `FrameBroker` | `src/OpenDive.Perception/Capture` | Latest Frame je Monitor, kein Queue-Wachstum |
| `DirtyRectMerger` | `src/OpenDive.Perception/Capture` | Überlappende/berührende Dirty-Rects zusammenfassen |
| `FlaUiAutomationService` | `src/OpenDive.Perception/UiAutomation` | UIA3 auf dediziertem MTA-Thread, Baumfilterung, Deadline |
| `UiTreeTextFormatter` | `src/OpenDive.Perception/UiAutomation` | Lesbarer, passwortfreier Diagnose-Dump |
| `FrameImageEncoder` | `src/OpenDive.Perception/Observation` | BGRA → skaliertes PNG/JPEG |
| `ObservationService` | `src/OpenDive.Perception/Observation` | Capture + UIA + Cursor zu `ScreenObservation` |

## Koordinaten und DPI

- Monitor-Geometrie und UIA-Bounding-Rectangles sind physische Bildschirmkoordinaten.
- Dirty-/Move-Rects sind relativ zum jeweiligen Monitorbild.
- WPF-DIP-Konvertierung gehört in die UI-Schicht, nicht in Perception.
- Negative Monitor-Ursprünge sind erlaubt.

## Capture-Ablauf

1. Monitore über `IMonitorService` ermitteln.
2. Pro Monitor eine passende DXGI-Output-Duplication finden (Name oder Bounds).
3. Frame mit Timeout anfordern.
4. Desktop-Ressource in eine Staging-Textur kopieren.
5. Dirty-/Move-Rects vor `ReleaseFrame` auslesen.
6. Staging-Textur mappen und zeilenweise in einen BGRA-Puffer kopieren.
7. Frame an den Broker veröffentlichen.
8. Bei Timeout oder Fehler: vorhandenen Frame weiterverwenden bzw. GDI-Fallback.

`ReleaseFrame` läuft in jedem Pfad über `finally`. Bei `DXGI_ERROR_ACCESS_LOST` wird die Session verworfen und im nächsten Capture neu aufgebaut.

## UIA-Ablauf

- Ein MTA-Thread besitzt die einzige `UIA3Automation`-Instanz.
- Aufrufer schicken Arbeitselemente über eine serialisierte Queue und erhalten ein `Task`.
- Traversierung: Vordergrundfenster → Control View Walker → Tiefe/Knotenlimit.
- Zwischen Knoten werden Deadline und Cancellation geprüft.
- Offscreen-Elemente werden mit Teilbaum übersprungen; Elemente ohne Fläche dienen weiter als Brücke zu Kindern.
- Ein blockierender COM-Aufruf in einer fremden App kann nicht hart abgebrochen werden. Deshalb: kurze Deadline, Teilbaum, degradierter Zustand, dokumentierte Grenze.

## Ziel-Fenster und Revalidierung

`UiCaptureOptions.WindowHandle` erlaubt es, einen bestimmten Top-Level-Handle statt des Vordergrundfensters zu erfassen. `UiTreeSnapshot` trennt deshalb:

- `ForegroundWindowHandle`: was der Nutzer tatsächlich im Vordergrund hat,
- `RootWindowHandle`: das Fenster, dessen UIA-Baum erfasst wurde.

`UiAutomationTargetValidator` cached einen Baum für wenige hundert Millisekunden und löst ein `TrackedTarget` davor und während Action-Sequenzen erneut auf. Bei `Missing`, `Ambiguous` oder einem falschen Root-Fenster wird die Sequenz abgebrochen.

## Privacy

- Passwortfelder: `IsPassword` → kein Value-Zugriff, Ausgabe `null`.
- Namen/Werte werden auf konfigurierbare Längen begrenzt.
- Screenshots werden nur im Speicher gehalten, außer der Diagnose-Modus schreibt sie bewusst.
- Der Diagnose-Output ist sensibel und nicht für öffentliche Issues geeignet.

## Diagnose

```powershell
dotnet run --project src/OpenDive.App -c Release -- --diagnostics observation --output "$env:TEMP\OpenDive-diag"
```

Ergebnis:

- `observation.json` – Monitore, Cursor, Warnungen, UI-Metadaten, Bildgrößen, Dirty-Rects
- `uia.json` – vollständiger UIA-Snapshot als JSON
- `uia.txt` – lesbarer, eingerückter UIA-Baum
- `monitor-<n>-<device>.png` – ein Screenshot pro Monitor

## Grenzen

- DRM/geschützte Fenster können schwarz oder maskiert sein.
- Secure Desktop (UAC, Lock Screen) ist nicht erfassbar.
- HDR-Formate werden in Phase 2 nicht konvertiert; die Session fällt auf GDI zurück.
- Sehr tiefe oder extrem große UIA-Bäume werden absichtlich gekürzt.
- Ein einzelner hängender UIA-COM-Aufruf kann erst nach Rückkehr des Aufrufs endgültig aufgeräumt werden.
