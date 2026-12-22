# Design-Referenzen (Stitch)

Quelle: Stitch-Projekt **OpenDive Desktop AI Suite**, ID `4824288886696778532`. Die Dateien wurden über die Stitch-CLI (`npx @google/stitch`) heruntergeladen und dienen als Design-Vorlage. Die App bleibt natives .NET/WPF – es gibt kein WebView und kein Electron.

## Screens

| Screen | Node-ID | Datei | Verwendung |
|---|---|---|---|
| Floating Studio Pill (Main HUD) | `node_16613065344373780418` | `floating-studio-pill/FloatingStudioPill.html` | **Phase 6:** Pill inkl. 18-Balken-Wellenform, Brand-Orb, Companion Modes, Confirmation Gate |
| Full-Screen Transparent Overlay HUD | `node_5961925907203788558` | `overlay-hud/OverlayHUD.html` | Visuelle Akzente für das Overlay |
| OpenDive – Brand Identity & App Icon Sheet | `node_12589028677861782847` | `source/images/opendive_brand_identity_sheet.jpg` | **Phase 6:** App-/Tray-Icon (`scripts/generate-icon.ps1` → `src/OpenDive.App/Assets/opendive.ico`) |
| Settings & Control Center | `node_7330698805757835058` | `settings-control-center/SettingsControlCenter.html` | **Phase 7:** vollständige Settings-UI |
| System Tray Popup Menu | `node_5830433089256915606` | `system-tray-popup/SystemTrayPopup.html` | **Phase 7:** Tray-Kontextmenü |

## Design-System

`source/DESIGN.md` enthält die Tokens; `source/tailwind.config.js` die Tailwind-Umsetzung.

- **Flächen:** Obsidian-Glass `#141418` auf Canvas `#0B0B0E`, 80–88 % Deckkraft, 28–32 px Backdrop-Blur (in WPF als geschichtete Halbtransparenz + Lichtkanten angenähert).
- **Akzente:** Primary `#8AEBFF`, Primary-Container `#22D3EE`, Secondary `#A5B4FC`; Warnung `#FFB957`, Fehler `#FF6B6B`, Erfolg `#34D399`.
- **Rim-Light:** 1 px `rgba(255,255,255,0.12)` plus Inset-Highlight `rgba(255,255,255,0.16–0.18)` an der Oberkante.
- **Schatten:** diffus `0 24px 48px -12px rgba(0,0,0,0.75–0.82)`, dazu ein dezenter Cyan-Glow.
- **Radien:** Pill/Wahltasten `999px`, Fenster `20–24px`, Karten `16px`, Controls `8–12px`.
- **Bewegung:** State-Change 120 ms, Surface-Enter 240 ms mit weichem Auslauf.
- **Typografie:** Albert Sans (Display), Commissioner (Body), Source Code Pro (Mono). In WPF verwenden wir die Windows-Systemschriften „Segoe UI Variable Display/Text“ und „Cascadia Mono“ als nächste Entsprechung.

Die Komponenten-Stickerbögen (Button, Card, Input, Tabs, Toggle, Typography) liegen unter `source/components/`.

`generated/opendive-icon-256.png` ist das aus dem Brand-Sheet erzeugte Icon-Vorschaubild.
