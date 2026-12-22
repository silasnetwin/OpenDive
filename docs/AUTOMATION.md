# Automation und Safety

Phase 3 verbindet Wahrnehmung mit kontrollierten Eingaben. Der Agent kann mehrere Aktionen als Sequenz ausführen, aber jede Aktion bleibt einzeln validiert und abbrechbar.

## Action-Sequenzen

Eine `ActionSequence` enthält:

- `Id`, `Goal` und `CompanionMode`,
- optionale `TargetWindowHandle` für Background-Aufgaben,
- eine geordnete Liste von `ActionStep`s.

Jeder `ActionStep` hat eine eindeutige ID, eine Beschreibung, eine `AutomationAction`, einen Risiko-Hinweis und optional ein erwartetes Ergebnis. `Validate()` prüft Pflichtfelder pro Aktionstyp.

Unterstützte Aktionen:

| Aktion | Ausführung |
|---|---|
| MovePointer | SendInput, human-like Pfad |
| Click / DoubleClick | UIA-Ziel oder physischer Punkt |
| Drag | SendInput mit garantiertem Button-Release |
| TypeText | Unicode-SendInput in Chunks |
| PressKey | Einzelkey oder Chord wie `Ctrl+S` |
| Scroll | Mausrad |
| FocusElement | UIA Focus |
| InvokeElement | UIA Invoke |
| SetValue | UIA Value.SetValue |
| ToggleElement | UIA Toggle |
| SelectElement | UIA SelectionItem |
| Wait | abbrechbare Verzögerung |

## Vor jedem Schritt

1. Pause/Not-Aus prüfen.
2. Ziel, falls vorhanden, gegen einen frischen UIA-Snapshot auflösen.
3. Bei `Missing`, `Ambiguous`, `InvalidWindow`: Sequenz blockieren und frische Observation anfordern.
4. Safety-Policy auswerten.
5. Bei Bedarf Bestätigung einholen.
6. Aktion ausführen.
7. Input-Settle abwarten, damit queued Events die Ziel-App erreichen.
8. Ergebnis an den Observer melden.

## Companion Modes

| Modus | Physische Eingabe | UIA-Aktion | Fokus stehlen | Verhalten |
|---|---|---|---|---|
| Drive | ja | ja | ja, mit Gate | volle Steuerung |
| Dry Run | nein | nein | nein | Schritte simulieren |
| Background | nein | ja | nein | Fenster-gebunden |
| Guide | nein | nein | nein | Hinweise/Annotationen |

Background Mode ist bewusst strikt: Kann ein Ziel nicht per UIA bedient werden, stoppt OpenDive mit einer Erklärung statt heimlich physisch einzugreifen.

## Input-Markierung

Jedes `SendInput`-Event setzt `dwExtraInfo` auf `0x4F440001`. Die Low-Level-Hooks:

- ignorieren ausschließlich diese eigenen Events,
- zählen andere Eingaben als Nutzeraktivität,
- pausieren bei Mausbewegung über einem kleinen Schwellwert, Tastendruck, Maustaste oder Wheel,
- blockieren niemals die weitere Eingabeverarbeitung.

## Kill-Switch

- Zweimal `Esc` innerhalb von 600 ms, solange die Hooks armed sind.
- Stopp-Button in der Testbench bzw. später in Pill/Tray.
- `ExecutionController.EmergencyStop` cancelt die Emergency-Token und weckt pausierte Waits mit `OperationCanceledException`.
- Ein Resume nach Emergency-Stop ist absichtlich nicht möglich.

Die Zeitlogik steckt in `DoubleEscapeDetector` und ist unit-getestet.

## Pause und Resume

- Echte Nutzereingabe setzt den Controller auf `Paused`.
- Der Executor wartet an der nächsten sicheren Grenze.
- `Resume` gibt den Wait frei.
- In der Testbench gibt es ein kurzes Suppression-Fenster, damit der Resume-Klick nicht sofort wieder als Pause zählt.
- Nach einer Pause wird das Ziel erneut validiert, bevor es weitergeht.

## Bestätigungen

`ConfirmationRequest` enthält Titel, Zusammenfassung, Details, Risiko, Zielbeschreibung und optionales Timeout. Die WPF-Bestätigung:

- zeigt Risiko und Ziel,
- fokussiert **Ablehnen**,
- lehnt bei Timeout ab,
- gibt bei Abbruch `Cancelled` zurück,
- erlaubt keine automatische Bestätigung.

## Risiko

`ActionRiskClassifier` kombiniert den Hinweis des Plans mit der Aktion:

- Passwortfeld + Text/SetValue → Critical
- `Alt+F4`, `Win+R`, `Ctrl+Shift+Esc` usw. → High
- Klick, Drag, UIA-Mutation → mindestens Medium

`DefaultSafetyPolicy`:

- verweigert physische Aktionen und Fokuswechsel im Background Mode,
- erlaubt in Dry Run/Guide nur die Simulation,
- verweigert ungültige Ziele,
- verlangt Bestätigung für High/Critical.

## Input-Settle

`SendInput` queued Events nur. Ohne Settle kann ein nachfolgender UIA-Schritt den Fokus ändern, bevor die Ziel-App alle Zeichen verarbeitet hat. `ActionExecutionContext.InputSettleDelay` (Standard 100 ms) wird nach Text-Chunks und physischen Schritten abgewartet. Das ist eine Sicherheits-/Zuverlässigkeitsgrenze, kein Modell-Roundtrip.

## Testbench

```powershell
dotnet run --project src/OpenDive.App -c Release -- --testbench
```

Die Sandbox enthält ein Textfeld und einen Zähler. Modi, Geschwindigkeit, Pause bei Nutzereingabe und erzwungene Bestätigung sind umschaltbar. Drive nutzt Fokus + physisches Tippen + UIA-Invoke; Background nutzt SetValue + UIA-Invoke.

## Bewusste Grenzen

- Pause greift an sicheren Aktionsgrenzen, nicht mitten in einem atomaren UIA-Call.
- UIA kann in fremden Apps hängen; der Worker hat Deadlines, kann einen laufenden COM-Call aber nicht hart abbrechen.
- Outcome-Verifikation vor `done` folgt in Phase 5.
- Ein globaler Not-Aus-Hotkey zusätzlich zu `Esc Esc` und Stopp-Button ist für die Agenten-Session-Verdrahtung vorgesehen.
