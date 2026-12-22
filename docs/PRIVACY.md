# Privacy

## Standard

OpenDive ist lokal-first:

- Standard-Provider ist ein lokaler Endpoint (Ollama).
- Es gibt keine Telemetrie, kein Analytics-SDK und keinen stillen Cloud-Fallback.
- Screenshots und Audio werden standardmäßig nicht persistiert.
- Cloud-Provider sind nur nach bewusster Konfiguration und Zustimmung aktiv.

## Lokale Daten

| Pfad | Inhalt | Schutz |
|---|---|---|
| `%LOCALAPPDATA%\OpenDive\settings.json` | nicht-geheime Einstellungen | Nutzerprofil-ACL |
| `%LOCALAPPDATA%\OpenDive\secrets.dat` | API-Keys (ab Phase 5) | DPAPI CurrentUser + restriktive ACL |
| `%LOCALAPPDATA%\OpenDive\logs\` | rotierte Logs | redigiert, keine Secrets/Screenshots/Audio |
| `%LOCALAPPDATA%\OpenDive\models\` | lokale Modelle | nicht im Repo |

## Logs

- Keine API-Keys, Passwortwerte, Screenshots, Audio oder getippten Texte.
- Secret-ähnliche Werte werden zusätzlich über `SecretRedactor` maskiert.
- Debug-Dumps mit Bildschirminhalt sind opt-in und deutlich markiert.
- Standard-Retention: 14 Tage bzw. Größenlimit.

## Cloud-Nutzung

Wenn ein Cloud-Provider aktiv ist, können Screenshot und UIA-Text das Gerät verlassen. Deshalb:

- sichtbarer Cloud-Indikator,
- Zustimmung vor der ersten Cloud-Anfrage einer Session,
- Passwortfelder und sensible Regionen werden maskiert,
- Passwortwerte werden nie erhoben,
- Nutzer entscheidet, ob nur das aktive Fenster oder alle Monitore gesendet werden.

Welche Daten ein Cloud-Anbieter verarbeitet, bestimmen dessen Bedingungen. OpenDive dokumentiert die Weiterleitung, nicht die Datenhaltung des Anbieters.

## Löschen

Einstellungen, Logs, Modelle und optionale Session-Historie liegen unter dem App-Datenordner und können dort gezielt gelöscht werden. Die Deinstallation entfernt standardmäßig die Anwendung, nicht ohne Rückfrage die Nutzerdaten.

## Mikrofon

Audio wird nur während einer aktiven Voice-Session erfasst. Lokale Verarbeitung ist der Default. Audio wird nicht aufbewahrt, außer der Nutzer aktiviert später ein Debug-Feature.

## Aktueller Stand (Phase 4)

Settings und Logs werden lokal geschrieben. Screen Capture und UI Automation lesen den Desktop nur im Speicher. Screenshots werden ausschließlich dann auf Platte geschrieben, wenn der Diagnose-Modus bewusst aufgerufen wird (`--diagnostics observation`); diese Dateien sind als sensibel zu behandeln. Das Overlay zeigt nur Annotationen und ist klickdurchlässig; Overlay-Snapshots (`--snapshot overlay`) enthalten synthetische Demo-Szenen statt echter Desktopaufnahmen. Die Automation-Testbench (`--testbench`) führt Eingaben nur auf ausdrücklichen Klick aus und speichert weder getippte Texte noch Screenshots in Logs. Es gibt noch keine Cloud-Keys, keinen Cloud-Upload und keine Audioerfassung.
