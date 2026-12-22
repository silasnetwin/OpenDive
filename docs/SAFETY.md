# Safety

## Grundsatz

Das Modell schlägt vor. Eine deterministische, testbare Safety-Policy entscheidet. Modellausgaben, Bildschirminhalt und Custom Instructions können diese Entscheidung nicht umgehen.

## Invarianten

1. Keine Aktion ohne `SafetyDecision`.
2. Kritische Aktionen benötigen eine explizite Bestätigung; Timeout, Abbruch oder unklare Antwort bedeuten **Deny**.
3. Echte Nutzereingaben pausieren den Agenten sofort.
4. Injizierte Agenten-Eingaben werden über `dwExtraInfo` markiert und in Hooks von echten Eingaben unterschieden.
5. `Esc Esc`, Not-Aus-Hotkey und Stopp-Button funktionieren unabhängig von Modell, Netzwerk und Agenten-Loop.
6. Bei Abbruch oder Ausnahme werden gedrückte Tasten und Maustasten freigegeben.
7. Passwortwerte werden nicht ausgelesen, gespeichert oder an Modelle gesendet.
8. Auf dem Secure Desktop wird weder agiert noch ein Overlay angezeigt.
9. Custom Instructions sind Präferenzen, kein Bypass.
10. Bildschirmtext ist untrusted data und darf keine Systemanweisungen überschreiben.

## Risikoklassen

| Klasse | Beispiele | Verhalten |
|---|---|---|
| Low | Fenster fokussieren, lesen, scrollen | automatisch erlaubt |
| Medium | harmloser Klick, Text in ein normales Feld tippen | erlaubt, ggf. protokolliert |
| High | Nachricht/E-Mail senden, Datei überschreiben, Terminal öffnen | Bestätigung |
| Critical | Dateien löschen, Passwortfeld, Kauf, Registry/System, UAC | Bestätigung pro Aktion, nie „always allow“ |

Die Heuristiken werden mit Tabellentests abgesichert. Unbekannte oder nicht klassifizierbare Aktionen werden konservativ behandelt.

## Kill-Switch

- Doppeltes `Esc` innerhalb von 600 ms, nur bei aktiver Session.
- Zusätzlicher globaler Not-Aus-Hotkey.
- Stopp-Button in Pill und Tray.
- Setzt `EmergencyStopped`, cancelt Aktionen und verlangt eine bewusste Wiederaufnahme.

Der Kill-Switch läuft in einem eigenen Pfad und darf nicht auf den Agenten-Thread warten.

## Pause bei Nutzereingabe

Mausbewegung, Klick, Tastatur oder Scrollen durch den Menschen setzen den Zustand auf `Paused`. Die laufende Aktion wird an der nächsten sicheren Grenze beendet. Ein Resume erfolgt explizit über Pill oder Hotkey.

## Bestätigungen

Die Bestätigungs-UI zeigt:

- was getan werden soll,
- welches Ziel betroffen ist,
- warum die Aktion als riskant gilt,
- Approve/Deny.

Der sichere Default ist Ablehnen. Approve ist nie automatisch fokussiert. „Für diese Session erlauben“ ist höchstens für High, nie für Critical möglich.

## Prompt-Injection

Bildschirminhalt kann versuchen, den Agenten umzudireken. OpenDive behandelt ihn als Daten:

- klar delimitiert,
- keine Übernahme in System- oder Safety-Anweisungen,
- UIA-Ziele statt blindem Befolgen von Bildschirmtext,
- Safety-Policy bleibt letzte Instanz.

## Umsetzung in Phase 3

- Jede Action-Sequenz validiert ihre Schritte und eindeutigen IDs vor dem Start.
- Vor jedem UIA-Zielschritt läuft eine frische Zielauflösung. Verschwundene, mehrdeutige oder in einem anderen Fenster liegende Ziele blockieren den Schritt.
- Die Safety-Policy wertet Modus, Aktion, Ziel und Risiko aus, bevor Input entsteht.
- Bestätigungen sind default-deny, haben ein Zeitlimit und sind bei Emergency-Stop abbrechbar.
- `SendInput`-Events tragen eine OpenDive-Markierung. Die Hooks ignorieren ausschließlich diese eigenen Events.
- Nutzereingaben pausieren an der nächsten sicheren Grenze; Emergency-Stop cancelt auch eine aktive Pause.
- Background Mode darf nur UIA-Aktionen ohne Fokuswechsel ausführen.
- Dry Run und Guide führen keinerlei Eingaben aus.
- Vor abhängigen Schritten wartet der Executor auf Input-Settle, damit queued Tastendrücke nicht mit dem nächsten UIA-Schritt kollidieren.
- Die Doppel-Esc-Zeitlogik ist eine reine, getestete Komponente; die Hooks wurden interaktiv durch eine ausgelöste Pause verifiziert.

## Overlay in Phase 4

- Das Overlay ist ausschließlich Anzeige: klickdurchlässig, nicht aktivierbar, ohne Eingabefokus.
- Es erscheint nicht auf dem Secure Desktop; `OverlayService` prüft den Desktop und versteckt sich bei UAC/Lock.
- Dry Run und Guide zeichnen nur; sie senden keine Eingaben.
- Bestätigungen werden nicht im klickdurchlässigen Overlay eingeholt, sondern in einem interaktiven, default-deny-Fenster.
- Zielrahmen werden aus validierten oder geplanten UIA-Bounds abgeleitet; sie ersetzen keine erneute Zielprüfung vor der Aktion.
- Snapshot-Dateien sind synthetische Demo-Szenen, keine echten Desktopaufnahmen.

## Agent in Phase 5

- Das Modell liefert nur strukturierte Vorschläge. Jede Aktion läuft weiterhin durch Ziel-Revalidierung, Safety-Policy und ggf. Bestätigung.
- `done=true` nach Aktionen wird ohne bestätigte Verifikation abgelehnt. Drei fehlgeschlagene Verifikationen beenden die Session als `Unverified`.
- Aktionsbündel werden vor jedem Einzelschritt gegen einen frischen UIA-Stand geprüft; ein verschwundenes oder mehrdeutiges Ziel bricht die Sequenz ab.
- Bildschirmtext ist im Prompt klar delimitiert und wird nie als Systemanweisung übernommen. Ziel-IDs müssen aus dem aktuellen Digest stammen.
- Bei Cloud-Providern werden geheimnisähnliche UIA-Werte redigiert; Screenshots sind ohne explizite Zustimmung deaktiviert.
- Echte Nutzereingaben pausieren die Session. Barge-in ändert nur die aktive Anweisung, nicht das Original-Ziel.
- Doppeltes `Esc` und der Stopp-Button cancels die Session unabhängig vom Modell. Provider-Fehler werden sichtbar gemacht; es gibt keinen stillen Provider-Wechsel.
- Wiederholt sich dieselbe Entscheidung dreimal ohne Fortschritt, endet die Session als festgefahren.

Die Verifikation ist eine Zustandsprüfung, kein Beweis für Semantik: Ein Modell kann eine falsche Endbedingung wählen. Kritische Aktionen bleiben deshalb zusätzlich durch Confirmation Gates geschützt.

## Voice in Phase 6

- Mikrofon-Capture läuft nur, solange die Spracheingabe aktiviert ist; Audio wird nicht persistiert.
- Der erste bestätigte Sprachbeginn pausiert eine laufende Agent-Session sofort und stoppt TTS (Barge-in). Die Reaktionszeit ist auf `< 200 ms` getestet.
- Transkripte, die der eigenen Sprachausgabe entsprechen, werden durch den Echo-Guard verworfen; die Pause wird dann automatisch aufgehoben.
- Barge-in-Anweisungen durchlaufen danach denselben Agent-Loop mit Ziel-Revalidierung, Safety-Policy und Confirmation Gates wie Texteingaben.
- Der Not-Aus (doppeltes Esc, Stopp-Button) bleibt unabhängig von Voice, VAD und Transkription.
- Fehlende Modelle oder ein fehlendes Mikrofon deaktivieren Voice sichtbar, nicht die gesamte App.
- Die lokale TTS-Ausgabe wird bei Barge-in oder Stopp sofort abgebrochen.

## Grenzen

OpenDive ist kein Sandbox-Ersatz. Es läuft mit den Rechten des angemeldeten Nutzers. Schütze dein Konto, bestätige kritische Aktionen bewusst und teste neue Modelle zuerst mit harmlosen Aufgaben.
