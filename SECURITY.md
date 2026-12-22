# Sicherheit

## Unterstützte Versionen

OpenDive befindet sich in aktiver Entwicklung. Sicherheitsfixes werden für den aktuellen `main`-Branch und die jeweils letzte Release-Version bereitgestellt.

## Eine Sicherheitslücke melden

Bitte öffne **kein** öffentliches Issue für Sicherheitslücken. Nutze stattdessen GitHubs private Security-Advisory-Funktion des Repositories oder kontaktiere die Maintainer direkt. Beschreibe:

- betroffene Version und Komponente,
- reproduzierbare Schritte oder einen Proof of Concept,
- erwartetes und tatsächliches Verhalten,
- mögliche Auswirkungen.

Du erhältst eine Eingangsbestätigung; Details zur Behebung werden vertraulich abgestimmt.

## Sicherheitsmodell

OpenDive führt Aktionen auf dem lokalen Desktop aus. Deshalb gilt:

- Das LLM ist nicht die Sicherheitsinstanz. Eine deterministische Policy entscheidet über Allow, Confirm oder Deny.
- Kritische Aktionen benötigen eine explizite Bestätigung; Timeout bedeutet Ablehnung.
- `Esc Esc`, Not-Aus-Hotkey und Stopp-Button funktionieren unabhängig vom Agenten-Loop.
- Injizierte Eingaben des Agenten werden über eine Markierung von echten Nutzereingaben unterschieden.
- Passwortfelder werden nicht ausgelesen und nicht an Modelle gesendet.
- Bildschirminhalt ist untrusted und darf keine System- oder Safety-Anweisungen überschreiben.
- Auf dem Secure Desktop wird weder agiert noch ein Overlay angezeigt.

## Daten und Geheimnisse

- API-Keys liegen ausschließlich DPAPI-geschützt (`CurrentUser`) in `%LOCALAPPDATA%\OpenDive\secrets.dat` und erscheinen nie in Settings, Logs oder Fehlermeldungen.
- Cloud-Provider erhalten Screenshots nur nach expliziter Einstellung; geheimnisähnliche UIA-Werte werden vorher redigiert.
- Mikrofon-Audio wird nur während aktiver Spracheingabe verarbeitet und nie persistiert.
- Modell-Downloads werden vor der Nutzung per SHA256 gegen die im Katalog hinterlegte Prüfsumme verifiziert.

## MCP-Server

Der optionale stdio-MCP-Server (`--mcp`) exponiert Observation und Input-Tools für andere Agenten:

- Standardmäßig deaktiviert.
- Jede Input-Aktion benötigt eine Einzelbestätigung; ohne Bestätigung wird sie abgelehnt.
- Aktionen laufen anschließend durch dieselbe Ziel-Revalidierung und Safety-Policy wie der interne Agent.
- Der Server schreibt nur JSON-RPC-Antworten nach stdout; Diagnostik geht in die Logs.

## Kein Ersatz für Wachsamkeit

OpenDive kann Fehler machen. Lasse kritische Aktionen – besonders Löschen, Senden, Bezahlen oder Terminal-Befehle – bestätigen und prüfe sie, bevor du sie freigibst.
