---
name: "OpenDive Liquid Glass"
description: "An ultra-modern Windows 11 desktop AI assistant design system built on Apple Liquid Glass dark obsidian surfaces, specular rim lighting, and electric cyan/indigo accents."
---

## Overview

OpenDive is a Windows 11 AI computer-use assistant designed with an Apple "Liquid Glass" dark aesthetic. The interface feels weightless, precise, and trustworthy—combining deep obsidian translucent surfaces (`#141418` with heavy frosted backdrop blur), subtle specular top-edge rim lighting, soft ambient drop shadows, and crisp 1px semi-transparent borders.

Electric cyan and indigo accents signify active AI perception, targeting, and voice responsiveness, while semantic amber and crimson are strictly reserved for safety confirmation gates and emergency stop controls.

## Colors

The palette anchors on deep obsidian neutrals (`#0B0B0E` canvas, `#141418` liquid glass surface) paired with luminous electric cyan (`#22D3EE` / `#8AEBFF`) for primary AI actions and soft indigo (`#818CF8`) for secondary mode states. All foreground `on-*` roles are calibrated for WCAG AA legibility against dark translucent glass.

- **Primary:** Electric cyan (`#8AEBFF` / `#22D3EE`) for active AI focus, selected modes, and primary actions.
- **Secondary:** Luminous indigo (`#A5B4FC`) for companion mode indicators, local model badges, and secondary highlights.
- **Obsidian Glass (`surface-glass`):** `#141418` used with `backdrop-blur-2xl` and `bg-surface-glass/80` for floating HUDs, windows, and flyouts.
- **Warning & Danger:** Amber (`#FFB957`) for Safety Confirmation Gates; Crimson (`#EF4444` / `#FFB4AB`) for the emergency stop button and destructive denials.

```yaml
colors:
  background: "#0B0B0E"
  on-background: "#F1F5F9"
  surface: "#0F1014"
  on-surface: "#F1F5F9"
  surface-glass: "#141418"
  surface-container-low: "#121216"
  surface-container: "#18181E"
  surface-container-high: "#1F2028"
  surface-container-highest: "#282933"
  on-surface-variant: "#A1A7B8"
  primary: "#8AEBFF"
  on-primary: "#00363E"
  primary-container: "#22D3EE"
  on-primary-container: "#00363E"
  secondary: "#A5B4FC"
  on-secondary: "#1E1B4B"
  secondary-container: "#312E81"
  on-secondary-container: "#E0E7FF"
  tertiary: "#FFB957"
  on-tertiary: "#462B00"
  tertiary-container: "#462B00"
  on-tertiary-container: "#FFDDB5"
  error: "#FF6B6B"
  on-error: "#450A0A"
  error-container: "#7F1D1D"
  on-error-container: "#FECACA"
  success: "#34D399"
  on-success: "#022C22"
  outline: "#64748B"
  outline-variant: "#2C2E3A"
  rim-light: "#FFFFFF"
```

## Typography

OpenDive pairs **Albert Sans** for crisp geometric headings and HUD titles with **Commissioner** for high-legibility desktop controls, settings labels, and body copy. **Source Code Pro** is used for keyboard shortcuts (`Ctrl+Alt+D`, `Esc Esc`), model identifiers (`qwen2.5vl:7b`), and masked API key inputs.

```yaml
typography:
  display-lg:
    fontFamily: "Albert Sans"
    fontSize: 36px
    fontWeight: 700
    lineHeight: 42px
    letterSpacing: -0.5px
  display-lg-mobile:
    fontFamily: "Albert Sans"
    fontSize: 28px
    fontWeight: 700
    lineHeight: 34px
    letterSpacing: -0.25px
  headline-lg:
    fontFamily: "Albert Sans"
    fontSize: 24px
    fontWeight: 600
    lineHeight: 30px
    letterSpacing: -0.25px
  headline-md:
    fontFamily: "Albert Sans"
    fontSize: 18px
    fontWeight: 600
    lineHeight: 24px
    letterSpacing: -0.1px
  title-md:
    fontFamily: "Albert Sans"
    fontSize: 15px
    fontWeight: 600
    lineHeight: 20px
    letterSpacing: 0px
  body-md:
    fontFamily: "Commissioner"
    fontSize: 14px
    fontWeight: 400
    lineHeight: 20px
    letterSpacing: 0px
  body-sm:
    fontFamily: "Commissioner"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 16px
    letterSpacing: 0.1px
  label-lg:
    fontFamily: "Commissioner"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 18px
    letterSpacing: 0.1px
  label-sm:
    fontFamily: "Commissioner"
    fontSize: 12px
    fontWeight: 600
    lineHeight: 14px
    letterSpacing: 0.3px
  mono-sm:
    fontFamily: "Source Code Pro"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 16px
    letterSpacing: 0px
```

## Layout & Spacing

Desktop-first Windows 11 spatial layout built on a strict 4px/8px grid. Floating HUDs and system tray flyouts use compact internal padding (`12px`–`16px`) to remain unobtrusive over active workspaces, while the Settings & Control Center uses a 240px frosted glass sidebar paired with a structured single-column content area (`24px`–`32px` padding).

```yaml
spacing:
  gutter-xs: 4px
  gutter-sm: 8px
  gutter-md: 12px
  gutter-lg: 16px
  gutter-xl: 24px
  section: 32px
  page-margin: 24px
```

## Elevation & Depth

Liquid Glass depth relies on layered translucency rather than opaque stacking:
- **Glass Surfaces:** `bg-surface-glass/80` (`#141418` at 80–85% opacity) combined with `backdrop-blur-2xl` and `backdrop-saturate-150`.
- **Specular Top-Edge Rim Lighting:** Every floating pill, card, and window features a crisp 1px semi-transparent border (`border-white/10`) and a subtle top-edge inner highlight (`shadow-[inset_0_1px_0_0_rgba(255,255,255,0.16)]`) to simulate overhead light catching bevelled glass.
- **Ambient Drop Shadows:** Deep, diffused dark shadows (`shadow-[0_24px_48px_-12px_rgba(0,0,0,0.75)]`) float HUD elements cleanly above underlying Windows 11 applications.
- **Accent Glows:** Interactive AI elements (brand orb, active targeting boxes, selected mode pills) emit a restrained cyan or indigo halo (`shadow-[0_0_20px_rgba(34,211,238,0.28)]`).

## Shapes

Generous, fluid radii define the Liquid Glass silhouette:
- **Floating Studio Pill & Mode Switchers:** Full capsule (`9999px`) for effortless peripheral scanning.
- **Windows & Flyout Menus:** `20px` (`xl`) to `24px` (`2xl`) outer corners matching modern Windows 11 + Apple glass geometry.
- **Cards & Provider Tiles:** `16px` (`lg`) with nested controls stepping down to `12px` (`md`) or `8px` (`DEFAULT`).

```yaml
rounded:
  sm: 6px
  DEFAULT: 8px
  md: 12px
  lg: 16px
  xl: 20px
  2xl: 24px
  full: 9999px
```

## Motion & Micro-interaction

Motion feels fluid, weightless, and immediate. Voice waveforms and the brand orb breathe smoothly, while safety gates and flyout menus spring open with crisp deceleration.

```yaml
motion:
  state-change:
    duration: 120ms
    delay: 0ms
    timingFunction: cubic-bezier(0.2, 0, 0, 1)
  surface-enter:
    duration: 240ms
    delay: 0ms
    timingFunction: cubic-bezier(0.16, 1, 0.3, 1)
  surface-exit:
    duration: 160ms
    delay: 0ms
    timingFunction: cubic-bezier(0.3, 0, 1, 1)
```

## Voice & Content Strategy

- **Tone:** Calm, technical, transparent, and safety-conscious. Never anthropomorphic or chatty.
- **Capitalisation:** Title Case for navigation items, mode names (`Drive`, `DryRun`, `Background`, `Guide`), and primary buttons; sentence case for descriptions, safety warnings, and status subtitles.
- **Terminology:** Always refer to execution modes as **Companion Modes**, local inference as **Local-First (Ollama)**, and confirmation prompts as **Safety Confirmation Gate**.
- **Action Labels:** Clear verb-first or outcome-explicit labels (`Approve`, `Deny (Default)`, `Test Connection`, `Open Pill`).

## Components

Component implementations live as individual HTML sticker sheet files in
`components/`. Each file contains the canonical, styled HTML components with
`<!-- COMPONENT: name -->` comment markers. Read each file before use.

- **Button** → `@components/button.html` — `button-primary`, `button-icon`, `button-with-icon`
- **Card** → `@components/card.html` — `card-elevated`, `card-action`, `card-interactive`, `card-interactive-2`
- **Input Field** → `@components/input-field.html` — `input-field-text`, `input-field-icon`
- **Tabs** → `@components/tabs.html` — `tabs-horizontal`, `tabs-with-icon`
- **Toggle** → `@components/toggle.html` — `toggle-standard`, `toggle-label`, `toggle-description`
- **Typography** → `@components/typography.html` — `typography-display`, `typography-body`, `typography-label`
