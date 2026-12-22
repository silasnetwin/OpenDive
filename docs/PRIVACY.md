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
| `%LOCALAPPDATA%\OpenDive\secrets.dat` | API-Keys | DPAPI CurrentUser + Nutzerprofil-ACL |
| `%LOCALAPPDATA%\OpenDive\logs\` | rotierte Logs | redigiert, keine Secrets/Screenshots/Audio |
| `%LOCALAPPDATA%\OpenDive\models\` | lokale Modelle | nicht im Repo |

## Logs

- Keine API-Keys, Passwortwerte, Screenshots, Audio oder getippten Texte.
- Secret-ähnliche Werte werden zusätzlich über `SecretRedactor` maskiert.
- Debug-Dumps mit Bildschirminhalt sind opt-in und deutlich markiert.
- Standard-Retention: 14 Tage bzw. Größenlimit.

## Cloud-Nutzung

Wenn ein Cloud-Provider aktiv ist, können Screenshot und UIA-Text das Gerät verlassen. Deshalb:

- sichtbarer Provider-Name in der Pill,
- Cloud-Screenshots nur nach explizit aktivierter Einstellung (`AllowCloudScreenshots`, Standard aus),
- bei nicht-lokalen Providern werden geheimnisähnliche UIA-Werte vor dem Versand redigiert,
- Passwortfelder und ihre Werte werden nie erhoben,
- das aktive Fenster ist die Standard-Beobachtung; alle Monitore sind ein bewusster Diagnose-Schritt.

Der UIA-Text kann auch ohne Screenshot sensible Inhalte des aktiven Fensters enthalten. Wer einen Cloud-Provider konfiguriert, entscheidet sich bewusst dafür, diesen Kontext an den Anbieter zu senden. Welche Daten ein Cloud-Anbieter verarbeitet, bestimmen dessen Bedingungen. OpenDive dokumentiert die Weiterleitung, nicht die Datenhaltung des Anbieters.

## Löschen

Einstellungen, Logs, Modelle und optionale Session-Historie liegen unter dem App-Datenordner und können dort gezielt gelöscht werden. Die Deinstallation entfernt standardmäßig die Anwendung, nicht ohne Rückfrage die Nutzerdaten.

## Mikrofon

Audio wird nur erfasst, solange die Spracheingabe in der Pill aktiv ist. Die Verarbeitung (VAD, Transkription) läuft lokal. Utterances werden im Arbeitsspeicher gehalten und nach der Transkription verworfen; es gibt keine Audio-Persistenz. Modelle liegen lokal im Models-Ordner. Eine optionale Sprachausgabe (SAPI) nutzt das Standard-Audiogerät.

## Aktueller Stand (Phase 6)

Settings und Logs werden lokal geschrieben. Screen Capture und UI Automation lesen den Desktop nur im Speicher. Screenshots werden ausschließlich dann auf Platte geschrieben, wenn der Diagnose-Modus bewusst aufgerufen wird (`--diagnostics observation`); diese Dateien sind als sensibel zu behandeln. Overlay- und Pill-Snapshots (`--snapshot overlay|pill`) sind synthetische Szenen statt echter Desktopaufnahmen.

API-Keys liegen DPAPI-geschützt in `secrets.dat` und sind an das Windows-Benutzerkonto gebunden. Der Agent sendet Beobachtungen nur an den konfigurierten Provider: lokal an Ollama bzw. einen lokalen OpenAI-kompatiblen Endpoint, oder – nach bewusster Einrichtung – an einen Cloud-Anbieter. Screenshots an Cloud-Provider sind standardmäßig deaktiviert. Mikrofon-Audio wird nicht gespeichert oder hochgeladen; die Transkription läuft lokal. Die Automation-Testbench (`--testbench`) führt Eingaben nur auf ausdrücklichen Klick aus und speichert weder getippte Texte noch Screenshots in Logs.
