# Voice

Phase 6 ergänzt die lokale Sprachsteuerung: Mikrofon-Capture, Voice Activity Detection, lokale Transkription, Barge-in, Echo-Schutz und optionale Sprachausgabe. Alles läuft standardmäßig lokal; es werden keine Audiodaten gespeichert oder hochgeladen.

## Pipeline

```text
WASAPI (NAudio)
  → 16 kHz mono float, Streaming-Resampler
  → VAD (Silero via sherpa-onnx, sonst Energy-Fallback)
  → VadSegmenter (Pre-Roll, Speech-Onset, Hangover, Max-Länge)
  → lokale Transkription (Whisper.net oder Sherpa-ONNX)
  → IntentBuffer / EchoGuard
  → Pill-Eingabe oder Barge-in an den laufenden Agenten
  → optional: Windows-SAPI-TTS
```

## Komponenten

| Komponente | Datei | Aufgabe |
|---|---|---|
| `WasapiAudioCapture` | `OpenDive.Voice/Capture` | Mikrofon-Capture, Downmix und Resampling auf 16 kHz mono |
| `PcmDecoder` / `StreamingResampler` | `OpenDive.Voice/Audio` | PCM-Formate lesen, blockweise resampeln |
| `SpectrumAnalyzer` | `OpenDive.Voice/Audio` | FFT für die 18-Balken-Wellenform der Pill |
| `EnergyVoiceActivityDetector` | `OpenDive.Voice/Vad` | adaptiver Noise-Floor, immer verfügbar |
| `SherpaSileroVoiceActivityDetector` | `OpenDive.Voice/Vad` | Silero-VAD über sherpa-onnx, optional |
| `VadSegmenter` | `OpenDive.Voice/Vad` | komplette Utterances mit Pre-Roll/Hangover |
| `WhisperTranscriber` | `OpenDive.Voice/Transcription` | Whisper.net mit lokalem ggml-Modell |
| `SherpaOnnxTranscriber` | `OpenDive.Voice/Transcription` | optionaler Parakeet-TDT-Transducer |
| `IntentBuffer` | `OpenDive.Voice/Interaction` | Partial-/Final-Merging über mehrere Turns |
| `EchoGuard` | `OpenDive.Voice/Interaction` | verwirft Transkripte, die der eigenen TTS entsprechen |
| `BargeInController` | `OpenDive.Voice/Interaction` | sofortige Pause + TTS-Stopp bei Spracheingabe |
| `WindowsSapiSpeechSynthesizer` | `OpenDive.Voice/Tts` | optionale lokale Sprachausgabe |
| `VoiceRuntimeService` | `OpenDive.App/Services` | Verdrahtung, Status-Stream zur Pill, Routing |

## Modelle

Modelle werden **nicht** mitgeliefert. Ablage unter `%LOCALAPPDATA%\OpenDive\models\`:

| Datei/Ordner | Zweck | Lizenz |
|---|---|---|
| `ggml-base.bin` (oder anderes ggml) | Whisper.net-Transkription | MIT (OpenAI Whisper) |
| `silero_vad.onnx` | Silero-VAD | MIT (Silero) |
| `parakeet-tdt-0.6b-v3/` mit `encoder.onnx`, `decoder.onnx`, `joiner.onnx`, `tokens.txt` | optionale Sherpa-ONNX-Transkription | CC-BY-4.0 (NVIDIA) |

Relative Pfade in den Einstellungen werden gegen den Models-Ordner aufgelöst; absolute Pfade bleiben unverändert. Fehlt ein Modell, meldet die Pill das sichtbar und der Agent läuft ohne Voice weiter. Ohne Silero-Modell nutzt die Segmentierung den Energy-VAD.

## Barge-in

- Der erste bestätigte Speech-Window während einer Agent-Session pausiert die Ausführung sofort (`ExecutionController.Pause`) und stoppt eine laufende TTS.
- Die Reaktion ist synchron mit dem VAD-Callback; die Zustandsmaschine prüft `Reaktion < 200 ms` in Tests.
- Das finale Transkript geht als Barge-in-Anweisung an den laufenden Agenten und setzt die Ausführung anschließend fort.
- Erkennt der `EchoGuard` das Transkript als eigenes TTS-Echo, wird die Pause automatisch aufgehoben.

## Echo-Schutz

Es gibt keine akustische Echokompensation. Stattdessen:

- TTS-Text und geschätzte Dauer werden gespeichert.
- Transkripte mit hoher Token-Überschneidung werden immer verworfen.
- Innerhalb eines Cooldowns nach dem Sprechen genügt eine geringere Überschneidung.
- Während der Agent läuft, spricht OpenDive keine Zwischenstatus – nur Abschluss- und Rückfrage-Meldungen.

## Intent-Buffer

- Partial-Updates ersetzen den aktuellen Text, Finals werden angehängt.
- Doppelte oder veraltete Partials werden ignoriert.
- Committete Intents bleiben erhalten, damit Werte aus Schritt 1 in Schritt 2 referenziert werden können.

## Pill

Die Pill folgt dem Stitch-Design „Floating Studio Pill“:

- 18-Balken-Wellenform, gespeist aus dem FFT-Spektrum der Mikrofonframes (cyan/indigo),
- Mark-Orb statt Textlogo,
- Companion-Mode-Chips (`Drive`, `DryRun`, `Background`, `Guide`),
- Mikrofon-Toggle und Not-Aus,
- inline Safety Confirmation Gate mit Risiko-Badge, Countdown und default-deny Buttons.

`--snapshot pill` rendert Idle-, Listening- und Confirmation-Zustände als PNG.

## Sprachausgabe

`WindowsSapiSpeechSynthesizer` nutzt die installierte Windows-SAPI-Stimme. Sie ist optional und standardmäßig aus. Bei Barge-in oder Stopp wird sie sofort abgebrochen.

## Tests

- PCM-Decoding, Streaming-Resampling, Level-Meter, FFT-Bänder
- Energy-VAD, Segmentierung (Blip-Verwerfung, Hangover, Max-Länge, Flush)
- Intent-Merging, Echo-Erkennung, Barge-in-Reaktionszeit und Idempotenz
- WAV-Header, Modell-Verfügbarkeit, Backend-Auswahl
- SAPI wird nur mit leerem Text berührt (kein Audio in Tests)

## Grenzen

- Whisper.net liefert Segmente am Ende einer Utterance; es gibt noch keine wortgenauen Live-Partials.
- Silero-VAD benötigt das ONNX-Modell und die sherpa-onnx Native-Runtime.
- Ohne Mikrofon oder Modell bleibt die Pill nutzbar, Voice meldet den Grund.
- Echte Audioqualität, Latenz und Echo-Verhalten müssen auf Geräten mit Mikrofon und Lautsprechern geprüft werden.
