# Google Stitch Prototype Guide — Native Windows 11 Audio Manager (WinUI 3)

Step-by-step guide and structured prompts to generate and connect the full prototype in [Google Stitch](https://stitch.withgoogle.com/) with an authentic **Windows 11 inbox look** (*Windows 11 Settings* and *Volume mixer*): **zero logos, zero visible app name, zero empty top title bar strip, and Windows system theme & accent colors only**.

---

## Step 0 — Setting Up Google Stitch

1. Open [Google Stitch](https://stitch.withgoogle.com/) and create a new project using the **Web / Desktop** canvas (`1280×800`).
2. *(Recommended)* Attach the matching visual reference from `docs/stitch/wireframes/` alongside each prompt to anchor the exact Windows 11 Settings proportions:
   - [`wireframes/01-mezclador-concept.jpg`](./wireframes/01-mezclador-concept.jpg) — Screen 1 (`Mixer` — Dark Mode)
   - [`wireframes/04-mezclador-tema-claro.jpg`](./wireframes/04-mezclador-tema-claro.jpg) — Screen 1 (`Mixer` — Light Mode)
   - [`wireframes/02-dispositivos-concept.jpg`](./wireframes/02-dispositivos-concept.jpg) — Screen 2 (`Devices`)
   - [`wireframes/03-tray-flyout-concept.jpg`](./wireframes/03-tray-flyout-concept.jpg) — Screen 4 (`System Tray Quick Flyout`)
   - Alternatively, open [`prototype-preview.html`](./prototype-preview.html) in a browser and capture the pure Windows 11 window directly for exact top-edge zero-gap alignment.

> **System Theme Note:** Prompts below target the native Windows 11 Dark Mica surface (`#202020`) and default system blue accent (`#60CDFF`), with an atomic iteration prompt at the end to generate the exact Light Mode (`#F3F3F3` / `#0067C0`) or alternate system accent variants.

---

## Prototype Screens (Generate One at a Time in Order)

> **Stitch Best Practice:** Generate **one screen per prompt** within the same Stitch project to preserve layout and component consistency across all views.

---

### Screen 1 — Mixer (Home View — Windows 11 Volume Mixer Style)

```text
Design an authentic Windows 11 first-party inbox desktop application screen (1280x800 desktop canvas) that looks indistinguishable from the built-in Windows 11 Settings app and Volume Mixer (WinUI 3, Fluent Design 2).

CRITICAL RULES:
- NO app logo, NO app name, and NO third-party branding anywhere in the window.
- Follow the Windows 11 system theme (neutral dark Mica #202020 window background, neutral #2B2B2B SettingsCard surfaces with subtle 1px borders) and use ONLY the single Windows system accent color (standard Windows blue #60CDFF in dark mode) for active controls, sliders, active toggles, and thin 3px audio level bars. No rainbow multi-color tags, no neon meters, no gold badges.
- Use thin monochrome Segoe Fluent Icons only and Segoe UI Variable typography.

Layout (full-bleed edge-to-edge Windows 11 Settings layout with ZERO empty top titlebar strip):
- NO separate empty top title bar row! Content extends all the way to the very top edge (12px top padding). Only the minimal Windows minimize, maximize, and close buttons float cleanly in the top-right corner (height 32px).
- Left NavigationView sidebar (236px wide) starting right at the top (12px from top edge):
  - Top: standard Windows 11 Settings search input box ("Buscar una opción") with magnifying glass icon, positioned immediately near the top-left edge.
  - Right below it, 4 clean monochrome nav items: "Mezclador" (active with subtle highlighted pill background and vertical 3px system accent indicator on the left), "Dispositivos", "Perfiles", and "Motor de audio".
- Main content pane filling the entire remaining width and height (padding 10px 24px 20px, NO wasted top or side margins):
  - Top header row aligned horizontally with the left search box (10px from top edge): 26px SemiBold title "Mezclador" on the left; clean subtle native ComboBox dropdown ("Perfil: Gaming y Discord") and quiet secondary text "48 kHz · 256 muestras" placed to the left of the floating top-right window controls (— ▢ ✕).
  - Section 1 ("Salidas"): 3 equal-width native Windows 11 SettingsCards side by side (8px rounded corners, 8px gap):
    1) Monochrome headphones icon + "A1 · Auriculares" (subtitle "Focusrite Scarlett · Reloj maestro"). Native mute icon button + WinUI 3 horizontal slider at 78% filled with the Windows system accent color + number "78", and a very thin 3px live audio level bar in the same system accent color directly beneath the slider. Subtle bottom row: "Solo" neutral toggle button and subtle text link "5 entradas".
    2) Monochrome speaker icon + "A2 · Altavoces" (subtitle "Realtek Optical"). Muted speaker icon + dimmed slider at 45% + "45" + subtle level bar. Bottom row: "Solo" button and "2 entradas".
    3) Monochrome audio-stream icon + "B1 · Virtual" (subtitle "Canal virtual"). Mute icon + accent slider at 85% + "85" + thin accent level bar. Bottom row: "Solo" button and "4 entradas".
  - Section 2 ("Aplicaciones y entradas"): header row with subtle filter pills ("Todas" active, "Aplicaciones", "Entradas") and neutral button "Añadir", followed by a tight vertical stack of 5 native Windows 11 SettingsCard rows (4px vertical gap between cards, exact Windows 11 Volume Mixer style):
    1) Mic icon | "Micrófono" (sub: "Shure MV7 · WASAPI") | mute icon + WinUI 3 accent slider (88) + thin accent level bar underneath | right side: 3 compact native Windows ToggleButtons labeled "A1", "A2", "B1" (only "B1" filled in Windows system accent color, A1 and A2 neutral) + small downward expander chevron.
    2) System sound icon | "Sistema" (sub: "Sonidos y navegador") | mute icon + accent slider (80) + thin level bar | ToggleButtons "A1", "A2", "B1" (all 3 active in system accent color) + chevron.
    3) Headset chat icon | "Discord" (sub: "Aplicación") | mute icon + accent slider (92) + thin level bar | ToggleButtons "A1" (active in accent), "A2" (neutral), "B1" (neutral) + chevron.
    4) Music note icon | "Spotify" (sub: "Aplicación") | mute icon + accent slider (62) + thin level bar | ToggleButtons "A1" (active), "A2" (active), "B1" (neutral) + chevron.
    5) Gamepad icon | "Juego" (sub: "Aplicación") | mute icon + accent slider (70) + thin level bar | ToggleButtons "A1" (active), "A2" (neutral), "B1" (active) + chevron.

Pure authentic Windows 11 inbox Settings UI. NO audio routing matrix grid, NO app logo, NO app name, NO custom brand colors.
```

---

### Screen 2 — Devices (`System > Sound > All sound devices` Style)

```text
Create the "Dispositivos" screen for the same authentic Windows 11 inbox desktop application (1280x800), keeping the exact same full-bleed top-aligned layout (NO empty top titlebar strip, search box and page title flush near the top edge with floating top-right window buttons, neutral dark Mica #202020 background, single Windows system accent color #60CDFF), and left NavigationView with "Dispositivos" now active.

Goal: A clean, native Windows 11 Settings adaptation of VB-Audio Matrix's slots list (managing physical outputs, inputs, virtual channels, and master clock without technical clutter).

Layout & Content (full width inside the right pane, compact 10px–12px top inset):
- Top header row aligned near the top edge: 26px SemiBold title "Dispositivos" on the left; neutral Windows button "Añadir dispositivo" positioned cleanly to the left of the floating top-right window controls.
- Subtle native filter pills: "Todos" (active), "Salidas", "Entradas", "Canales virtuales".
- Section "Salidas" — tight vertical stack of native Windows 11 SettingsCards (4px gap):
  1) Monochrome headphones icon | "A1 · Auriculares" (subtitle "Focusrite Scarlett 2i2 · ASIO · 48 kHz · 5,3 ms") | right side: subtle text badge "Reloj maestro" (neutral/accent tinted, not gold/neon), native WinUI 3 ToggleSwitch ON (in system accent color), right chevron ">".
  2) Monochrome speaker icon | "A2 · Altavoces" (subtitle "Realtek Optical · WASAPI · 48 kHz · 8,0 ms") | right side: subtle neutral button "Usar como maestro", ToggleSwitch ON, right chevron ">".
  3) Monochrome virtual-bus icon | "B1 · Virtual" (subtitle "Canal virtual · 48 kHz · 2,6 ms") | right side: quiet secondary text "Sincronizado", ToggleSwitch ON, right chevron ">".
- Section "Entradas" — tight vertical stack of native SettingsCards (4px gap):
  4) Monochrome microphone icon | "Micrófono principal" (subtitle "Shure MV7 · WASAPI · 48 kHz · 6,4 ms") | ToggleSwitch ON, right chevron ">".
  5) Monochrome line-in icon | "Interfaz Línea 1-2" (subtitle "Focusrite Scarlett · ASIO · 48 kHz · 5,3 ms") | ToggleSwitch ON, right chevron ">".
- Bottom single SettingsCard titled "Estado del motor de audio": subtitle "Activo · Reloj maestro: Focusrite Scarlett (48 kHz) · 0 cortes", right side neutral button "Reiniciar motor".

NO logo, NO app title, NO multi-color badges—strictly authentic Windows 11 Settings appearance.
```

---

### Screen 3 — Profiles (Native `SettingsCard` Stack)

```text
Create the "Perfiles" screen for the same authentic Windows 11 inbox desktop application (1280x800), keeping the exact same full-bleed top-aligned layout (NO empty top titlebar strip, floating top-right window controls) and left NavigationView with "Perfiles" now active.

Layout & Content (full width inside right pane, compact 10px top inset):
- Top header row: 26px SemiBold title "Perfiles" on the left; native primary button (system accent color) "Guardar estado actual" to the left of the floating window controls.
- Section "Perfiles guardados" — clean vertical stack of 4 native Windows 11 SettingsCards (4px gap):
  1) Monochrome gamepad icon | "Gaming y Discord" (subtitle "Mic → B1 · Discord → A1 · Juego → A1, B1 · Atajo: Ctrl+Alt+1") | right side: subtle accent text "Activo" + subtle icon button "Más opciones (...)".
  2) Monochrome video-call icon | "Reunión de trabajo" (subtitle "Prioriza micrófono y voz en A1 · Silencia música y juegos · Atajo: Ctrl+Alt+2") | right side: neutral button "Aplicar" + "...".
  3) Monochrome speaker icon | "Estudio y altavoces" (subtitle "Envía música y sistema a A2 Altavoces · Atajo: Ctrl+Alt+3") | right side: neutral button "Aplicar" + "...".
  4) Monochrome moon icon | "Modo noche" (subtitle "Todo el audio a A1 Auriculares con límite al 60% · Atajo: Ctrl+Alt+4") | right side: neutral button "Aplicar" + "...".
- Section "Automatización" — single SettingsCard:
  - Title "Cambio automático por aplicación", subtitle "Aplica 'Reunión de trabajo' automáticamente al abrir Teams o Zoom", right side native WinUI 3 ToggleSwitch ON.

NO logo, NO app name, strictly native Windows 11 Settings typography and monochrome icons.
```

---

### Screen 4 — System Tray Quick Flyout (Windows 11 Quick Settings / Sound Flyout Style)

```text
Create an authentic Windows 11 taskbar Sound Flyout popup (360px wide, ~480px tall, 12px rounded corners, dark Acrylic/Mica #242424 surface with subtle 1px border and soft shadow, positioned over a subtle blurred dark Windows 11 desktop background).

CRITICAL RULES:
- NO app logo, NO app name, NO brand header—start directly with controls just like the built-in Windows 11 Quick Settings / Volume Mixer flyout.
- Use ONLY the single Windows system accent color (#60CDFF) and monochrome Segoe Fluent Icons.

Layout & Content (top to bottom):
- Compact top row: subtle native ComboBox on the left ("Gaming y Discord") and two small monochrome icon buttons on the right (open full window icon, settings gear icon).
- Section "Salidas": 3 clean compact volume rows (just like Windows 11 Quick Settings sliders):
  1) Headphones icon + "A1 · Auriculares" + subtle "Maestro" caption | mute button + system accent horizontal slider (78) + thin 2px accent level bar underneath.
  2) Speaker icon + "A2 · Altavoces" | muted icon + dimmed slider (45).
  3) Stream icon + "B1 · Virtual" | mute button + system accent slider (85) + thin 2px accent level bar.
- Hairline horizontal divider.
- Section "Aplicaciones": 4 compact rows (exact Windows 11 Win+Ctrl+V Volume Mixer flyout style):
  1) Mic icon + "Micrófono" | accent slider (88) + mute icon.
  2) Chat icon + "Discord" | accent slider (92) + mute icon.
  3) Music icon + "Spotify" | accent slider (62) + mute icon.
  4) Globe icon + "Sistema" | accent slider (80) + mute icon.
- Bottom subtle Windows 11 flyout footer bar (slightly darker surface): "Silenciar todo" subtle text button on left and "Más opciones de volumen" link on right.
```

---

### Screen 5 — Audio Engine Settings (Exact Windows 11 Settings Style)

```text
Create the "Motor de audio" settings screen for the same authentic Windows 11 inbox desktop application (1280x800), keeping the exact same full-bleed top-aligned layout (NO empty top titlebar strip, floating top-right window controls) and left NavigationView with "Motor de audio" active.

Layout & Content (full width inside right pane, compact 10px top inset):
- Top header row: 26px SemiBold title "Motor de audio" flush near the top edge.
- Section "Calidad y latencia" (vertical stack of native SettingsCards with 4px gap):
  1) "Frecuencia de muestreo" (subtitle "Frecuencia base de mezcla para todos los dispositivos") | native ComboBox "48 000 Hz (Recomendado)".
  2) "Tamaño de búfer" (subtitle "Menor latencia requiere más uso de CPU") | native ComboBox "256 muestras (5,3 ms)".
  3) "Sincronización de reloj" (subtitle "Cómo se ajustan los dispositivos secundarios al reloj maestro") | native ComboBox "Automática (Suave)".
  4) "Reconexión automática de USB" (subtitle "Restaura micrófonos e interfaces al volver a conectarlos") | native ToggleSwitch ON.
  5) "Estado del motor" (subtitle "Funcionando correctamente · 0 cortes detectados") | neutral button "Reiniciar motor".
- Section "Sistema" (vertical stack of SettingsCards with 4px gap):
  1) "Tema y colores" (subtitle "Usa automáticamente el tema y color de énfasis configurados en Windows") | subtle link "Abrir colores de Windows ↗".
  2) "Iniciar con Windows" (subtitle "Abrir minimizado en el área de notificación") | ToggleSwitch ON.
  3) "Mostrar medidores de nivel" (subtitle "Muestra una barra sutil de actividad debajo de cada control de volumen") | ToggleSwitch ON.

NO logo, NO app name, 100% native Windows 11 Settings style.
```

---

## Atomic Iteration Prompts (Rule: One Change per Prompt)

- **Generate the Windows 11 Light Mode variant:**
  > *"Create the Windows 11 Light Mode version of the Mezclador screen using neutral Mica light background (#F3F3F3), crisp white translucent SettingsCards (#FBFBFB with subtle hairline borders), dark primary text (#1A1A1A), and Windows system blue accent (#0067C0). Keep zero logos, zero app name, and zero empty top titlebar strip so the UI starts flush near the top edge."*
- **Verify adaptability with another Windows system accent color (e.g., Teal):**
  > *"Change only the Windows system accent color across all active sliders, toggle buttons, navigation indicator, and level bars from blue to Windows Teal (#008272 in light / #4CC2B5 in dark) to verify full system-accent adaptability."*
- **Preview an expanded `SettingsExpander` row (Windows 11 Volume Mixer style):**
  > *"Expand the 'Micrófono' SettingsCard row downward in native Windows 11 SettingsExpander style to reveal two clean sub-rows: 'Monitorización directa' with a ToggleSwitch and 'Dispositivo de entrada' with a native ComboBox."*
