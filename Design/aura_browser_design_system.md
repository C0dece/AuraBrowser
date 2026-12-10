---
name: "Aura Browser Design System"
description: "A high-craft desktop web browser design system blending Chrome Refresh Material You geometry, Vivaldi power-user modularity, and Windows 11 Acrylic/Mica glassmorphism."
---

## Overview

Aura is a modern desktop web browser designed for power users who want Google Chrome's clean Material You clarity, Vivaldi's deep layout customization, and native Windows 11 Acrylic/Mica depth. The interface balances airy, translucent window chrome with crisp, high-contrast content surfaces.

- **Style:** Hybrid Material You + Windows 11 Fluent Acrylic/Mica glassmorphism.
- **Iconography:** Crisp inline SVG vector icons only (Lucide/Fluent 1.5px–1.75px stroke style). Never use emojis or icon fonts as UI icons.
- **Craft:** Subtle 1px hairline borders, layered ambient depth shadows, and disciplined 4px/8px spacing across every toolbar, panel, and internal page.

## Colors

The palette is anchored by a clear Fluent/Chrome sapphire blue primary (`#005BBF` light, `#ADC7FF` dark) paired with cool slate-tinted neutrals that give Acrylic and Mica surfaces natural warmth and legibility in both Light and Dark themes. Semantic tab-group hues and status colors sit at the top level for consistent cross-theme recognition.

```yaml
colors:
  success: "#137333"
  warning: "#B06000"
  group-blue: "#1A73E8"
  group-teal: "#007B83"
  group-amber: "#D56E0C"
  group-purple: "#8430CE"
  group-rose: "#D93025"
  light:
    primary: "#005BBF"
    on-primary: "#FFFFFF"
    primary-container: "#1A73E8"
    on-primary-container: "#FFFFFF"
    secondary: "#475E8C"
    on-secondary: "#FFFFFF"
    secondary-container: "#B2C9FE"
    on-secondary-container: "#3D5481"
    tertiary: "#9E4300"
    on-tertiary: "#FFFFFF"
    tertiary-container: "#C55500"
    on-tertiary-container: "#060606"
    error: "#BA1A1A"
    on-error: "#FFFFFF"
    error-container: "#FFDAD6"
    on-error-container: "#93000A"
    background: "#F9F9FF"
    on-background: "#191C23"
    surface: "#F9F9FF"
    surface-dim: "#D8D9E3"
    surface-bright: "#F9F9FF"
    surface-container-lowest: "#FFFFFF"
    surface-container-low: "#F2F3FD"
    surface-container: "#ECEDF7"
    surface-container-high: "#E6E8F2"
    surface-container-highest: "#E0E2EC"
    on-surface: "#191C23"
    surface-variant: "#DEE2F2"
    on-surface-variant: "#414754"
    outline: "#727785"
    outline-variant: "#C1C6D6"
    inverse-surface: "#2D3038"
    inverse-on-surface: "#EFF0FA"
    inverse-primary: "#ADC7FF"
  dark:
    primary: "#ADC7FF"
    on-primary: "#002E68"
    primary-container: "#1A73E8"
    on-primary-container: "#FFFFFF"
    secondary: "#AFC7FB"
    on-secondary: "#15305B"
    secondary-container: "#2E4673"
    on-secondary-container: "#9EB5E8"
    tertiary: "#FFB691"
    on-tertiary: "#552100"
    tertiary-container: "#C55500"
    on-tertiary-container: "#060606"
    error: "#FFB4AB"
    on-error: "#690005"
    error-container: "#93000A"
    on-error-container: "#FFDAD6"
    background: "#10131A"
    on-background: "#E0E2EC"
    surface: "#10131A"
    surface-dim: "#10131A"
    surface-bright: "#363941"
    surface-container-lowest: "#0B0E15"
    surface-container-low: "#191C23"
    surface-container: "#1D2027"
    surface-container-high: "#272A31"
    surface-container-highest: "#32353C"
    on-surface: "#E0E2EC"
    surface-variant: "#414754"
    on-surface-variant: "#C1C6D6"
    outline: "#8B909F"
    outline-variant: "#414754"
    inverse-surface: "#E0E2EC"
    inverse-on-surface: "#2D3038"
    inverse-primary: "#005BC0"
```

## Typography

Aura pairs **Afacad Flux** for clean geometric display and page titles with **Instrument Sans** for crisp, high-legibility UI labels, tabs, and settings controls, and **Source Code Pro** for URLs, omnibox paths, keyboard shortcuts, and extension IDs.

Icons: inline SVG (Lucide/Fluent style)

```yaml
typography:
  display-md:
    fontFamily: "Afacad Flux"
    fontSize: 36px
    fontWeight: 600
    lineHeight: 44px
    letterSpacing: -0.5px
  display-md-mobile:
    fontFamily: "Afacad Flux"
    fontSize: 28px
    fontWeight: 600
    lineHeight: 34px
    letterSpacing: -0.25px
  headline-lg:
    fontFamily: "Afacad Flux"
    fontSize: 26px
    fontWeight: 600
    lineHeight: 32px
    letterSpacing: -0.25px
  headline-md:
    fontFamily: "Afacad Flux"
    fontSize: 20px
    fontWeight: 600
    lineHeight: 28px
    letterSpacing: 0px
  title-md:
    fontFamily: "Instrument Sans"
    fontSize: 15px
    fontWeight: 600
    lineHeight: 22px
    letterSpacing: 0px
  body-md:
    fontFamily: "Instrument Sans"
    fontSize: 13px
    fontWeight: 400
    lineHeight: 20px
    letterSpacing: 0px
  body-sm:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 16px
    letterSpacing: 0px
  label-lg:
    fontFamily: "Instrument Sans"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 18px
    letterSpacing: 0px
  label-md:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 16px
    letterSpacing: 0.1px
  label-sm:
    fontFamily: "Instrument Sans"
    fontSize: 11px
    fontWeight: 500
    lineHeight: 14px
    letterSpacing: 0.2px
  mono-sm:
    fontFamily: "Source Code Pro"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 16px
    letterSpacing: 0px
```

## Layout & Spacing

Desktop browser chrome uses a tight, disciplined 4px/8px grid so toolbars stay compact without feeling cramped:
- **Titlebar & Tab Strip:** 38px height.
- **Address & Action Toolbar:** 40px height.
- **Bookmarks Bar:** 28px height.
- **Left Sidebar Rail:** 42px width; docked slide-out drawer: 280px width.
- **Bottom Status Bar:** 26px height.
- **Internal Pages (`aura://settings`, `aura://extensions`):** Fluid desktop grid with 24px gutters and generous 32px section rhythm.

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

Aura combines Windows 11 Acrylic/Mica translucency with Material You tonal layering:
- **Window Frame (Mica/Acrylic):** Translucent surface (`bg-light-surface-container/80 dark:bg-dark-surface-container/80`) with `backdrop-blur-xl` and a crisp 1px outer border (`border-light-outline-variant/60 dark:border-dark-outline-variant/50`).
- **Active Tab & Toolbar Merge:** The active tab shares the exact background of the Address Toolbar below it (`bg-light-surface-container-lowest dark:bg-dark-surface-container-low`), creating a seamless Chrome Refresh merged tab-to-toolbar silhouette.
- **Floating Popovers & Detached Windows:** Elevated with `backdrop-blur-2xl`, 1px border, and diffused ambient shadow (`shadow-2xl`).

## Shapes

Chrome Refresh pill geometry meets Windows 11 rounded window corners (`12px` window frame, `8px` cards and popovers, `9999px` omnibox and action pills).

```yaml
rounded:
  xs: 4px
  sm: 6px
  DEFAULT: 8px
  md: 12px
  lg: 16px
  xl: 24px
  full: 9999px
```

## Motion & Micro-interaction

Interactions feel immediate and native to Windows 11 desktop software. Hover and active states respond in 100ms; popovers and drawers enter smoothly with ease-out deceleration.

```yaml
motion:
  state-change:
    duration: 100ms
    delay: 0ms
    timingFunction: ease-out
  surface-enter:
    duration: 200ms
    delay: 0ms
    timingFunction: cubic-bezier(0.2, 0, 0, 1)
  surface-exit:
    duration: 140ms
    delay: 0ms
    timingFunction: cubic-bezier(0.3, 0, 1, 1)
```

## Voice & Content Strategy

- **Tone:** Crisp, technical, empowering, and calm. No marketing fluff or emojis.
- **Capitalisation:** Sentence case for all settings labels, permissions, and tooltips; Title Case for Workspace names and major section headers.
- **Formatting:** Use `tabular-nums` for zoom percentages (`125%`, `100%`), tab counts, and RAM metrics (`142 MB`).

## Components

Component implementations live as individual HTML sticker sheet files in
`components/`. Each file contains the canonical, styled HTML components with
`<!-- COMPONENT: name -->` comment markers. Read each file before use.

- **Button** → `@components/button.html` — `button-primary`, `button-icon`, `button-with-icon`
- **Card** → `@components/card.html` — `card-elevated`, `card-action`, `card-interactive`, `card-interactive-2`
- **Tabs** → `@components/tabs.html` — `tabs-horizontal`, `tabs-with-icon`
- **Toggle** → `@components/toggle.html` — `toggle-standard`, `toggle-label`, `toggle-description`
