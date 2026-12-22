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
- `Esc Esc`, Not-Aus-Hotkey und Stopp-Button müssen unabhängig vom Agenten-Loop funktionieren.
- Injizierte Eingaben des Agenten dürfen nicht mit echten Nutzereingaben verwechselt werden.
- Passwortfelder werden nicht ausgelesen und nicht an Modelle gesendet.
- Bildschirminhalt ist untrusted und darf keine System- oder Safety-Anweisungen überschreiben.
- Auf dem Secure Desktop wird weder agiert noch ein Overlay angezeigt.

## Kein Ersatz für Wachsamkeit

OpenDive kann Fehler machen. Lasse kritische Aktionen – besonders Löschen, Senden, Bezahlen oder Terminal-Befehle – bestätigen und prüfe sie, bevor du sie freigibst.
