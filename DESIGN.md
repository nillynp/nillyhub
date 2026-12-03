# NillyGraphics Suite — Official Design System (`DESIGN.md`)

> **Visual DNA:** Structural craft, tactile elevation, and component ergonomics inspired by **Ariakit** (`ariakit.com`) — rendered **100% in the NillyGraphics Suite Color Palette** (Matte Dark Obsidian + Signature Nilly Orange `#FC961F` + Monokai Studio Semantics).
>
> **Brand:** Nilly graphics (`Nillygraphics` · Sotiris Christos) — [https://nillygraphics.com/](https://nillygraphics.com/)  
> **Architecture Standard:** Ultra-lightweight native Windows `.NET Framework 4.x` (`csc.exe`, zero Electron/Node, zero telemetry, `0 MB` idle RAM, `<100ms` cold start, DPAPI local encryption).

---

## 1. Core Design Philosophy

1. **Ariakit Geometry, Nilly Colors (Never Borrow Foreign Brand Colors):**
   - We adopt Ariakit's **physical depth, spacing discipline, tactile bevels, crisp borders, single-row header ergonomics, `Ctrl+K` command bar, and split-pane clarity**.
   - We strictly use **NillyGraphics' own Dark Obsidian + Nilly Orange (`#FC961F`) palette** everywhere. Do **not** use Ariakit's cobalt blue (`#007ACC`) as a primary brand accent.
2. **Tactile Precision Over Flat Boxes:**
   - Controls must never look like dead flat rectangles. Buttons, pills, and comboboxes use subtle **top-lit 1px bevel highlights**, crisp `1px` borders, and soft bottom shadows that subtly depress on click.
   - Text inputs, prompt composers, and terminal consoles sit **recessed** in a darker well (`#141519`) with an inner shadow so users immediately feel where to type.
3. **Calm Matte Contrast:**
   - Backgrounds are cool-neutral dark obsidian — never muddy blue/purple, never harsh pure `#000000` (except optional OLED Black mode), paired with warm off-white text (`#F4F3EC`) for zero eye strain during 8+ hour coding or studio sessions.
4. **Speed Is Part of the Aesthetic:**
   - Every paint cycle is double-buffered (`OptimizedDoubleBuffer`), every Win32 titlebar and scrollbar is native dark (`DwmSetWindowAttribute` + `DarkMode_Explorer`), and DPI scaling is crisp (`SetProcessDPIAware`).

---

## 2. Color Palette (NillyGraphics Official Tokens)

### 2.1 Dark Obsidian Surfaces (Default Theme — 4-Level Depth Hierarchy)

| Token | Hex | RGB | Role / Elevation |
| :--- | :--- | :--- | :--- |
| `--bg-well` | `#141519` | `20, 21, 25` | **Level 0 (Recessed):** Prompt inputs, PowerShell console, code output well, input hover `#101115` |
| `--bg-pane` | `#181A20` | `24, 26, 32` | **Level 1 (Card / Pane):** Split AI panes, showcase cards, code containers, footer |
| `--bg-canvas` | `#1E2027` | `30, 32, 39` | **Level 2 (Canvas & Header):** Main window background, sticky top header, pane gutters |
| `--bg-elevated` | `#252831` | `37, 40, 49` | **Level 3 (Floating):** Modal dialogs, settings drawers, dropdown menus, command palette (`Ctrl+K`) |
| `--bg-hover` | `#2D313C` | `45, 49, 60` | Hover lift for list rows, tabs, menu items |
| `--bg-active` | `#362A1B` | `54, 42, 27` | Selected row / active pill warm amber-tinted surface |

#### Pure OLED Black Variant (Optional Mode for Terminal Focus)
- `--bg-well`: `#090A0D` · `--bg-pane`: `#0E1014` · `--bg-canvas`: `#14161B` · `--bg-elevated`: `#1C1F26` · `--border-subtle`: `#262A34`

#### Light Paper Variant (Optional Mode)
- `--bg-well`: `#FFFFFF` · `--bg-pane`: `#F8F9FB` · `--bg-canvas`: `#EEF1F5` · `--bg-elevated`: `#FFFFFF` · `--border-subtle`: `#D2D8E2` · `--fg-primary`: `#181C24` · Primary accent remains **Nilly Orange `#E58010` / `#FC961F`**.

---

### 2.2 Borders & Tactile Highlights (Dark Mode)

| Token | Value | Usage |
| :--- | :--- | :--- |
| `--border-subtle` | `#2E323D` | `1px` crisp pane, card, pill, and code-block borders |
| `--border-elevated` | `#3B404E` | `1px` dialog borders, structural dividers, active comboboxes |
| `--border-hover` | `#4D5366` | Interactive button/pill hover border |
| `--bevel-top` | `rgba(255, 255, 255, 0.07)` | `1px` top inner edge on tactile buttons & pills |
| `--bevel-bottom` | `rgba(0, 0, 0, 0.35)` | `1px` bottom inner edge on tactile buttons & pills |
| `--control-fill` | `rgba(255, 255, 255, 0.05)` | Secondary button & toolbar button resting fill (`hover: 0.10`) |

---

### 2.3 Text & Foreground Hierarchy (Dark Mode)

| Token | Hex | Usage |
| :--- | :--- | :--- |
| `--fg-primary` | `#F4F3EC` | Primary headings, active tab text, main body copy (warm studio white) |
| `--fg-secondary` | `#C8CCD4` | Descriptions, inactive toolbar labels, secondary copy |
| `--fg-muted` | `#8E95A5` | Metadata, timestamps, token counts, placeholder text, breadcrumbs |
| `--fg-subtle` | `#5C6374` | Code line numbers, disabled states, `/` breadcrumb separators |

---

### 2.4 Signature Brand & Semantic Accents

| Token | Hex | RGB | Role |
| :--- | :--- | :--- | :--- |
| `--accent-primary` | **`#FC961F`** | `252, 150, 31` | **Nilly Orange (Primary Brand):** Primary CTA buttons, `2px` focus rings, `3px` active tab bar, active switches, Claude pane badge |
| `--accent-hover` | `#E58414` | `229, 132, 20` | Primary button hover state |
| `--accent-pressed` | `#CC720C` | `204, 114, 12` | Primary button active/depressed state |
| `--accent-tint` | `rgba(252, 150, 31, 0.14)` | — | Soft amber pill fill, active badge background |
| `--accent-border` | `rgba(252, 150, 31, 0.42)` | — | Focused input / active pane border glow |
| `--sem-cyan` | `#66D9EF` | `102, 217, 239` | **Studio Cyan:** Info badges, links, Gemini pane badge, read-only status |
| `--sem-green` | `#A6E22E` | `166, 226, 46` | **Monokai Green:** Success, connected API dot, ChatGPT pane badge, safe cmdlets |
| `--sem-magenta` | `#F92672` | `249, 38, 114` | **Hot Magenta:** Errors, destructive actions, stop/abort, custom/PowerShell alert |
| `--sem-yellow` | `#E6DB74` | `230, 219, 116` | **Studio Yellow:** Warnings, search match highlight, string literals |
| `--sem-lavender` | `#AE81FF` | `174, 129, 255` | **Monokai Violet:** Reasoning/thinking blocks, numbers, Custom/Ollama AI badge |

#### Multi-AI Provider Identity Mapping (`NillyShell AI`)
- **Anthropic Claude** → `#FC961F` (Nilly Orange)
- **OpenAI ChatGPT** → `#A6E22E` (Monokai Green)
- **Google Gemini** → `#66D9EF` (Studio Cyan)
- **Custom / OpenRouter / DeepSeek / Groq / Ollama** → `#AE81FF` (Monokai Violet)
- **PowerShell Console** → `#F92672` / `#FC961F` prompt glyph (`PS>`) on `#141519`

---

### 2.5 Code & Terminal Syntax Highlighting (Monokai-Studio Dark)

| Syntax Element | Hex |
| :--- | :--- |
| Keywords (`if`, `function`, `return`, `import`) | `#F92672` |
| Operators & Storage (`=`, `const`, `param`, `$`) | `#FC961F` |
| Types, Cmdlets & Properties (`Get-ChildItem`, `String`) | `#66D9EF` |
| Functions & Methods | `#A6E22E` |
| Strings & Paths | `#E6DB74` |
| Numbers & Constants | `#AE81FF` |
| Comments & Dim Metadata | `#6E7485` |
| Default Code / Terminal Stdout | `#F4F3EC` |
| Terminal Stderr | `#F92672` |

---

## 3. Typography System

- **UI Sans-Serif:** `Segoe UI Variable` / `Segoe UI` (Windows native crisp rendering via `ClearTypeGridFit`)
- **Monospace (Terminal, Code, Prompts, Metrics):** `Cascadia Mono` → fallback `Consolas` → `Courier New`

| Scale Level | Size | Weight | Line Height | Usage |
| :--- | :--- | :--- | :--- | :--- |
| **App / Dialog Title** | `16px–18px` (`12pt–13.5pt`) | Bold (`700`) | `1.25` | Top brand title, modal dialog headers |
| **Section Heading** | `13px–14px` (`10pt–10.5pt`) | Semibold (`600`) | `1.3` | Settings groups, pane titles |
| **Body & Controls** | `12.5px–13px` (`9.2pt–9.8pt`) | Regular / Medium | `1.45` | Buttons, inputs, chat prose, list items |
| **Code & Terminal** | `13px–14px` (`9.5pt–10.5pt`) | Regular (`400`) | `1.5` | PowerShell stdout, AI code blocks, JSON |
| **Micro Badges / Telemetry** | `10.5px–11.5px` (`8pt–8.5pt`) | Bold (`700`) | `1.2` | Model pills, `Ctrl+K` hint, `tok/s`, `ms`, `\$` cost |

---

## 4. Geometry, Radii & Spacing Rhythm (Ariakit Ergonomics)

### 4.1 Border Radii
- `4px` — Inline code chips, compact badge tags, scrollbar thumbs
- `6px` — Text inputs, comboboxes, compact toolbar buttons, small checkboxes
- `8px` — Primary/secondary buttons, profile pills, command-palette rows
- `12px` — Split AI panes, PowerShell container, cards, grouped settings panels
- `14px–16px` — Modal dialogs (`Settings`, `Diff Viewer`, `Ctrl+K Command Palette`)
- `9999px` (Full Pill) — Status dots, provider pills, toggle switches, layout chips (`1 | 2 | 3 | 4`)

### 4.2 Spacing & Layout Rhythm
- **Top Sticky Header:** `52px`–`56px` height, `#1E2027` background, `1px` bottom border `#2E323D`
  - Left zone: `[Vector App Emblem]` + **App Name** + `[Profile / Version Pill]` + `/` + `[Active Workspace Breadcrumb]`
  - Center/Left trigger: Tactile `Ctrl+K` Command Palette pill (`#141519` recessed fill)
  - Right zone: Split Layout segmented pill (`1 | 2 | 3 | 4`) + PowerShell toggle + Primary **Settings** / **Broadcast** CTA (`#FC961F`) + Theme toggle
- **Pane Gutters:** `8px`–`10px` breathing space (`#1E2027` canvas showing between `#181A20` rounded panes)
- **Pane Header:** `40px` height, subtle `#1C1E25` header strip, colored provider dot, model combobox pill, role badge, live telemetry (`tok/s · ms · \$`), quick icons (`Relay`, `Copy`, `Clear`, `Pane Settings`), and a **`3px` bottom accent bar** in `#FC961F` (or provider color) when focused/streaming
- **Modal Dialog Padding:** `20px`–`24px` outer padding, `12px`–`16px` between sections, `8px` between related controls

---

## 5. Tactile Component Specifications

### 5.1 Tactile Secondary Button (Ariakit Bevel, Nilly Surface)
- **Fill:** `#252831` (or `rgba(255,255,255,0.05)` over `#1E2027`)
- **Border:** `1px solid #3B404E` (`hover: #52586B`)
- **Top Highlight:** `1px` inset top line `rgba(255, 255, 255, 0.08)`
- **Bottom Shadow:** `1px` inset bottom line `rgba(0, 0, 0, 0.35)`
- **Pressed State:** Text shifts `+1px` down, top highlight inverted to inner shadow

### 5.2 Primary CTA Button (Nilly Orange)
- **Fill:** `#FC961F` (`hover: #E58414`, `pressed: #CC720C`)
- **Text:** `#141519` (Dark Obsidian Bold — high WCAG AAA contrast `> 8.5:1` on orange!)
- **Top Highlight:** `1px` inset `rgba(255, 255, 255, 0.25)`
- **Focus Ring:** `2px` outer outline `#FC961F` with `2px` offset

### 5.3 Recessed Input / Prompt Composer / Terminal Well
- **Fill:** `#141519` (`hover: #111216`)
- **Border:** `1px solid #2E323D` (`focus: 1.5px solid #FC961F`)
- **Top Inner Shadow:** `1px–2px` subtle `rgba(0, 0, 0, 0.45)` line inside top edge for recessed depth

### 5.4 Segmented Tab / Layout Bar
- Track fill: `#141519`, `1px solid #2E323D`, `8px` radius, `3px` internal padding
- Active segment: `#252831` fill, `#F4F3EC` text, subtle top highlight + `2px` bottom `#FC961F` accent bar (or solid `#FC961F` pill with `#141519` bold text for primary mode toggle)

### 5.5 Focus & Keyboard-First Accessibility (Ariakit Principle)
- Every interactive control supports full keyboard navigation (`Tab`, `Esc` closes modals/palette, `Ctrl+K` opens Command Palette, `Ctrl+Enter` sends prompt, `Ctrl+1..4` focuses pane, `Ctrl+Shift+1..4` switches layout split, `Ctrl+\`` toggles PowerShell drawer).
- Visible `#FC961F` focus indicator on keyboard focus.

### 5.6 NillyHub Responsive Layout
- Group search, filters and actions using the interaction patterns in [Ariakit Toolbar](https://ariakit.com/components/toolbar), [Tab](https://ariakit.com/components/tab) and [Menu](https://ariakit.com/components/menu). Measure button labels and reserve a usable search width; never overlap the brand to fit an action.
- On compact widths keep Sync, appearance and search visible. Place suite actions and Windows settings under the keyboard-accessible `⋯` menu and return focus to its button on close.
- Reserve space for the status and the Hub update action before displaying secondary footer links. Center card columns using their real margins and leave a stable scrollbar gutter.
- Use [Ariakit's Tooltip pattern](https://ariakit.com/components/tooltip) as a reference for supplementary card text. Keep the full app name and versions available without widening cards, and keep disabled icon states consistent with the menu and click targets.
- Use [Ariakit's scrollable Dialog example](https://ariakit.com/examples/dialog-backdrop-scrollable) as a reference: fit modals to the screen, wrap their text, and scroll the body without moving the confirmation and close buttons. On narrow screens, place each comparison metric above its two values.
- Use the existing native WinForms controls and Nilly colors. Do not add a web runtime or dependencies.

### 5.7 Shared Suite Interactions

Use the official [Ariakit Toolbar example](https://ariakit.com/examples/toolbar), [Button example](https://ariakit.com/examples/button), and [Tooltip example](https://ariakit.com/examples/tooltip) as interaction references. Ariakit components are unstyled by default; the shared colors remain Nilly's.

| State | Shared behavior |
| :--- | :--- |
| Resting / hovered | Charcoal secondary buttons, distinct lighter fill and border on pointer hover. Primary stays orange (`#FC961F` → `#FFA940`). |
| Pressed | Charcoal darkens to `#202225`; orange deepens to `#E58414`. Disabled controls don't activate or show enabled feedback. |
| Keyboard focus | Contrast ring, generally 2 px orange (dark ink inside an orange button where needed). Active tabs keep a separate indicator. |
| Icon-only or abbreviated action | Provide an accessible name independently of the tooltip. Use a short description and its shortcut, if one exists, on hover and keyboard focus. |
| Overflow | Keep primary controls visible; measure action groups, wrap or move secondary actions to a menu, and clip only supplementary text with a way to read it in full. |

Use a single WinForms button implementation (`AkButton` in `desktop/NillyHub.cs`). `scripts/Sync-WinFormsDesign.ps1` copies it into catalog checkouts before building, preserving the existing single-file builds. `design/web/suite-controls.*` supplies matching behavior for the two apps that already use HTML; `scripts/Sync-WebDesign.ps1` copies those assets. WPF and specialized controls implement the same states natively. No React, WebView, timer loop, or new service is added to the native apps.

---

## 6. Native Windows Implementation Checklist (C# `.NET Framework 4.x`)

Every NillySuite desktop app implementing this design system MUST include:
1. `SetProcessDPIAware()` before `Application.Run()`.
2. `DwmSetWindowAttribute(hwnd, 20/19, 1, 4)` for native Windows 10/11 dark titlebars.
3. `SetWindowTheme(handle, "DarkMode_Explorer", null)` for native dark scrollbars.
4. `OptimizedDoubleBuffer | AllPaintingInWmPaint | UserPaint | ResizeRedraw` on all custom-drawn controls (zero flicker!).
5. Crisp `GraphicsPath` rounded rectangles with `SmoothingMode.AntiAlias` and `TextRenderingHint.ClearTypeGridFit`.
6. **Zero plaintext secrets:** Any API keys or credentials use Windows **DPAPI** (`ProtectedData.Protect` with `DataProtectionScope.CurrentUser` + app-specific entropy).
7. **Zero bloat:** Strictly C# 5 compatible (`csc.exe`), zero external runtime dependencies, `TrimMemory()` working-set trim, `0 MB` idle RAM when closed, zero telemetry.
8. Shared theme awareness via `%LOCALAPPDATA%\NillySuite\suite.theme`.

---

*Maintained by **Nilly graphics (Sotiris Christos)** — Official Design System Reference for all NillySuite Windows apps & tools.*
