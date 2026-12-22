# OpenDive – Erweiterte Feature-Spezifikation & 1.x-Anforderungen

Dieses Dokument ergänzt unseren bestehenden Phasenplan um bewährte Konzepte aus offenen Computer-Use-Architekturen sowie gezielte Lösungen für bekannte Schwachstellen aktueller Desktop-Agenten.

---

## 1. Ausführungsmodi (Companion Modes)
OpenDive soll über die Pill und die Einstellungen vier klar getrennte Arbeitsmodi unterstützen:
1. **Drive (Standard):** Volle Vordergrund-Steuerung mit Safety-Gates.
2. **Dry Run (Vorschau / Simulation):** Der Agent plant die nächsten Schritte und zeichnet sie über das Overlay ein, führt aber **keine** Maus- oder Tastatureingaben aus (ideal zum Testen neuer Prompts oder Modelle).
3. **Background (Fenster-gebunden):** Der Agent zielt gezielt auf ein ausgewähltes Hintergrundfenster (via UI Automation / Fenster-Handle), ohne den Fokus des Nutzers zu stehlen. Falls eine App keine Hintergrund-Eingaben akzeptiert, stoppt OpenDive sauber mit einem Hinweis.
4. **Guide (Visueller Assistent):** Der Agent klickt nicht selbst, sondern führt den Nutzer per Overlay-Markierungen, Pfeilen und Sprach-/Texthinweisen durch eine Aufgabe.

---

## 2. Lokale Schnellbefehle (Zero-LLM Fast Path)
Einfache, eindeutige System- und Navigationsbefehle sollen **ohne Modell-Aufruf** in < 50 ms lokal ausgeführt werden:
- **App-Starts:** z. B. „Öffne Firefox“, „Starte Explorer“, „Öffne Taschenrechner“ (inkl. unscharfer Namenssuche und Rückfrage bei Mehrdeutigkeit).
- **Navigation & Medien:** „Scrolle runter/hoch“, „Drücke Enter/Escape/Leertaste“, „Nächster Tab“, „Fenster minimieren/maximieren“.

---

## 3. Zuverlässigkeits- & Echtzeit-Mechaniken (Lessons Learned)
Folgende Punkte müssen zwingend in den Agent-Loop (Phase 5) und die Automation-Engine (Phase 3) integriert werden:

### A. Aktions-Sequenzen statt Einzel-Pingpong (Action Batching)
- Vorhersehbare, zusammengehörige Schritte (z. B. *Textfeld fokussieren → Text eingeben → Enter drücken*) sollen als **kompakte Sequenz** in einem Modell-Turn geplant und ausgeführt werden, statt nach jedem Einzelschritt einen neuen Screenshot-Roundtrip abzuwarten.
- Vor jedem Einzelschritt der Sequenz prüft OpenDive blitzschnell über UIA/Fenster-Status, ob das Ziel noch gültig ist; falls sich ein Fenster unerwartet geschlossen oder verschoben hat, wird die Sequenz sofort abgebrochen und ein frischer Frame angefordert.

### B. Stale-Frame-Schutz & Adaptive Bildraten
- Während Aktionen laufen, beobachtet `FrameBroker` den Bildschirm weiter, verwirft aber veraltete Koordinaten konsequent, sobald sich das Ziel-Fenster bewegt hat.
- **Change-Detection:** Neue Screenshots werden nur dann an das Modell gesendet, wenn sich der relevante Bildbereich (Dirty-Rects) tatsächlich verändert hat – das spart lokal VRAM/Rechenzeit und bei Cloud-APIs Tokens und Rate-Limits.

### C. Echte Ergebnis-Verifikation (Outcome Verification)
- Ein häufiger Fehler von Vision-Modellen ist, ein Formular auszufüllen, aber den finalen Button („Speichern“, „Senden“, „OK“) zu vergessen und die Aufgabe trotzdem als `done` zu melden.
- Vor dem Abschluss (`done = true`) muss der Verifier prüfen, ob die im Nutzerziel geforderte Endbedingung (UIA-Zustandsänderung, Fensterwechsel oder visueller Diff) tatsächlich eingetreten ist.

### D. Delta-Korrekturen bei Live-Interrupts (Barge-In)
- Wenn der Nutzer während eines laufenden Tasks per Sprache oder Text eingreift („Nein, nimm doch die andere Datei“), merkt sich OpenDive die bereits erfolgreich abgeschlossenen Schritte sowie das ursprüngliche Ziel und führt nur die Anpassung aus, statt von vorn zu beginnen.
- Nach einer Pause durch echte Nutzereingabe (`UserInputDetected`) prüft OpenDive beim Fortsetzen, ob das ursprüngliche UI-Element noch existiert.

### E. Durchgehende Session & Multi-Step-Referenzen
- Wechsel zwischen Sprache, Text und verschiedenen Providern (z. B. lokal → Cloud) dürfen die laufende Session nicht zurücksetzen.
- Der Kontext-Manager behält Referenzen über mehrere Schritte hinweg (z. B. Werte, die in Schritt 1 aus einer Tabelle gelesen und in Schritt 2 in eine andere App eingetragen werden).

---

## 4. Erweiterte Provider- & Voice-Unterstützung
- **Lokale Modelle (Standard):**
  - **Vision/LLM:** Ollama, llama.cpp sowie beliebige lokale OpenAI-kompatible Server (z. B. LM Studio / MiniCPM / Qwen-VL).
  - **Lokale Spracherkennung:** `whisper.cpp` (via Whisper.net) **plus optionale Unterstützung für `sherpa-onnx` (Parakeet TDT v3)** für extrem schnelle, latenzarme Offline-Transkription (analog zu unserer Architektur in *Klang-WPF*).
- **Optionale Cloud- & Abo-Anbindungen:**
  - Klassische API-Keys (DPAPI-verschlüsselt): OpenAI, Anthropic, Google Gemini, OpenRouter, Custom Endpoints.
  - **Echtzeit-Streaming (optional):** Unterstützung für Gemini Live / OpenAI Realtime für kontinuierliches Screen-Sharing mit Zwei-Wege-Audio.
  - **ChatGPT-Abo-Brücke (optional):** Möglichkeit, eine lokal installierte **Codex CLI** als Provider anzubinden, um bestehende ChatGPT-Pläne ohne separaten API-Key zu nutzen.
  - **Local MCP-Server (optional):** Bereitstellung der Screen-Observation- und Input-Tools über einen lokalen `stdio`-MCP-Server (mit Einzelbestätigung pro Aktion), damit Coding-Agenten wie OpenCode/OpenKot OpenDive direkt steuern können.

---

## 5. Lokales Benchmarking & Session-History
- **Messwerte pro Schritt:** Erfassung von Time-to-First-Action, Gesamtdauer pro Aufgabe, Erfolgsrate und optionalen Token-/Kostenangaben in der lokalen Session-Historie (letzte 50 Aufgaben einsehbar, komplett löschbar).
