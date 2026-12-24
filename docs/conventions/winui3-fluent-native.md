---
description: Strict MVVM, WinUI 3, XAML, and native Windows 11 (Fluent Design 2) UI conventions.
---

# WinUI 3, MVVM & Native Windows 11 Design Rules

---

## 1. Strict Native Windows 11 Visual Fidelity (Canonical Design: `docs/design/simple-audio.pen`)

**Design-first rule (mandatory):** Before implementing any task that touches the UI, layout, navigation, controls, or visual design, **first update [`docs/design/simple-audio.pen`](../design/simple-audio.pen)** (via pen.dev) and **wait for explicit user confirmation** before writing or modifying any application code.

The UI must match the canonical pen.dev design file under [`docs/design/simple-audio.pen`](../design/simple-audio.pen) (migrated from `docs/stitch/final/` and kept aligned with the current app state) and look **100% indistinguishable from a built-in Windows 11 app** (*Windows 11 Settings* and *Volume mixer*):

- **Zero external branding:** never place logos or third-party brand marks in the main window, sidebar, or system tray flyout.
- **Native WinUI 3 TitleBar with centered search (no empty title bar strip):** `MainWindow` uses `ExtendsContentIntoTitleBar = true` with `MicaBackdrop` and the native WinUI 3 `TitleBar` layout:
  - Left: back button (`←`) + quiet generic window caption (e.g., `Gestor de audio`, localized via `.resw`, no logo).
  - Center: pill-shaped `AutoSuggestBox` search bar (`Buscar una configuración`) directly inside the title bar so zero top space is wasted.
  - Right: standard Windows `— ▢ ✕` caption buttons.
  - Below: left `NavigationView` (3 main items: `Mezclador`, `Dispositivos`, `Perfiles`, plus footer `Ajustes` / Settings tab) and main content pane.
- **5 Approved Views (`docs/design/simple-audio.pen`):**
  1. `Mezclador` — Header (`Mezclador`, telemetry `48 kHz · 256 muestras`, dual view-mode switcher between **Vista estándar** and **Mezclador (Avanzado)**, and profile `ComboBox` defaulting to `Predeterminado`). Standard view shows 3-column `Salidas` cards (`A1`, `A2`, `B1` with `Solo` + source count link), and separate `Entradas` (with `+ Añadir`) then `Aplicaciones` sections (`4px`-gap `SettingsExpander` stack with `A1`/`A2`/`B1` toggle buttons). Advanced console view shows 3 side-by-side panels (`Entradas`, `Aplicaciones`, `Salidas`) with vertical faders, shared dB scale, stereo L/R meters, `A1`/`A2`/`B1` route toggles, and per-strip Mute/`Solo`.
  2. `Dispositivos` — Filter pills (`Todos`/`Salidas`/`Entradas`/`Canales virtuales`), grouped `Salidas` & `Entradas` `SettingsCard` rows (`Reloj maestro` tag, `Usar como maestro`, `ToggleSwitch`, chevron), and bottom `Estado del motor de audio` card (`Reiniciar motor`).
  3. `Perfiles` — Primary accent `Guardar estado actual` button (dialog includes name, description, and Segoe Fluent Icons picker), and `Perfiles guardados` `SettingsCard` list (`Activo` / `Aplicar` / `...`) seeded with a single standard `Predeterminado` profile (no automatic process switching).
  4. `Ajustes` (footer navigation item) — `Motor de audio` (`Frecuencia de muestreo`, `Tamaño de búfer`, `Sincronización de reloj`, `Reconexión automática de USB`, `Estado del motor`) and `Sistema` (`Tema y colores` launching `ms-settings:colors`, `Iniciar con Windows`, `Mostrar medidores de nivel`, `Modo avanzado del mezclador`).
  5. `Control de volumen (Tray Flyout)` — System tray Quick Sound Flyout anchored above the taskbar (profile `ComboBox` + expand/settings icons, `Salidas`, `Aplicaciones`, and footer with `Silenciar todo` + `Más opciones de volumen`).
- **100% Windows system theme & accent colors:**
  - **FORBIDDEN:** setting `RequestedTheme="Dark"` or `RequestedTheme="Light"` in `App.xaml` or pages — omit it so the app automatically tracks the user's Windows Light/Dark theme.
  - **FORBIDDEN:** hardcoding hex brand colors, multicolor per-bus badges, gold badges, or neon green/yellow/red VU meters. Use **exclusively** WinUI 3 system `ThemeResource` brushes:
    - Accent: `AccentFillColorDefaultBrush`, `AccentTextFillColorPrimaryBrush`, `TextOnAccentFillColorPrimaryBrush`.
    - Surfaces: `CardBackgroundFillColorDefaultBrush`, `CardBackgroundFillColorSecondaryBrush`, `CardStrokeColorDefaultBrush`, `ControlFillColorDefaultBrush`, `LayerFillColorDefaultBrush`.
    - Typography: `TextFillColorPrimaryBrush`, `TextFillColorSecondaryBrush`, `TextFillColorTertiaryBrush`.
    - Clipping / Errors: `SystemFillColorCriticalBrush` (only for real clipping > `-1 dB` or critical errors).
- **Native controls & spacing:**
  - Use `SettingsCard` and `SettingsExpander` (`CommunityToolkit.WinUI.Controls.SettingsControls`) with the signature **`4px` vertical gap** inside groups and `16px` between sections.
  - Use `NavigationView`, `AutoSuggestBox`, `Slider`, `ToggleSwitch`, `ToggleButton`, `ComboBox`, `Segoe UI Variable` typography (`tabular-nums` for numbers/dB/kHz/ms), and thin monochrome **`Segoe Fluent Icons`** (`FontIcon` / `SymbolIcon`).
- **No NxM routing matrix:** represent routing via compact native `ToggleButton` groups (`A1`, `A2`, `B1`) per source row, highlighted with `AccentFillColorDefaultBrush` when active.
- **Subtle level meters:** render a slim `3px` horizontal audio activity bar directly beneath volume sliders using `AccentFillColorDefaultBrush` (matching *Windows 11 Settings → System → Sound*).

---

## 2. Strict MVVM (`CommunityToolkit.Mvvm`)

- Derive ViewModels from `ObservableObject` as `public sealed partial class ...`.
- Use **`CommunityToolkit.Mvvm` Source Generators**:
  - `[ObservableProperty]` instead of manual `SetProperty` boilerplate.
  - `[RelayCommand]` / `[RelayCommand(CanExecute = ...)]` for all user actions.
- **Forbidden inside ViewModels:**
  - Referencing `Microsoft.UI.Xaml.*` directly (dispatch UI updates via `IUiDispatcher`).
  - Instantiating services with `new` or holding references to `Window` / XAML controls.
  - Containing low-level audio engine code (WASAPI/COM/NAudio).
- **Code-behind (`.xaml.cs`):**
  - Keep strictly minimal: `InitializeComponent()`, `ViewModel` wiring, `SetTitleBar` / drag rectangles, focus, or pure visual behaviors. Zero business logic or direct audio calls.

---

## 3. XAML Conventions & WinUI 3 Performance

- **Default to compiled `{x:Bind}`** over `{Binding}` for compile-time safety, performance, and AOT readiness. Explicitly declare `Mode=OneWay` or `Mode=TwoWay` whenever values update dynamically.
- **Keep visual trees shallow:** prefer flat `Grid`/`StackPanel` layouts, `x:Load` for deferred sections, and virtualized containers (`ItemsRepeater` / `ListView`) for dynamic lists.
- **Throttled live metering:**
  - Update `3px` audio level bars at a capped cadence (30–60 FPS) using a single `DispatcherQueueTimer` loop — **never** fire `PropertyChanged` hundreds of times per second from the audio thread.
  - Prefer lightweight visual updates (e.g., `ScaleTransform` / lightweight width binding) that avoid full layout passes per frame.
- **Smooth `Slider` interaction:** never recreate or reset `ObservableCollection` items while a user is dragging a volume slider.
- **Accessibility & keyboard navigation:** provide `AutomationProperties.Name` on icon-only buttons (mute, solo, expand), logical tab order, and clean keyboard shortcuts.
- **Localization-ready:** keep all user-facing strings out of C# code; externalize them in `.resw` resource files (`Strings/`) using `x:Uid` in XAML.

---

## 4. Window Lifecycle & System Tray (`Tray`)

- Encapsulate the tray icon and **Quick Sound Flyout** (`H.NotifyIcon.WinUI`) inside a dedicated service under `SimpleAudio.App/Tray/`.
- The Quick Sound Flyout and the main window must share the **same reactive domain state** (single source of truth): volume, mute, and profile changes reflect immediately in both surfaces.
- When "Minimize to tray" is enabled, closing the window hides it cleanly without disrupting the audio engine; dispose the tray icon and audio engine deterministically on true application exit.
