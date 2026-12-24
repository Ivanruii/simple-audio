# Project Architecture & Design Patterns (.NET 10 + WinUI 3)

This document defines the reference architecture, design patterns, concurrency model, and Architecture Decision Records (ADRs) for building a clean, testable, extensible, and real-time-safe native Windows 11 audio manager.

---

## 1. Overview: Hexagonal Architecture (Ports & Adapters) + MVVM

The solution enforces strict separation between the **pure domain**, the **Windows audio engine**, and the **WinUI 3 presentation layer**:

```mermaid
flowchart TB
    subgraph App["src/SimpleAudio.App (WinUI 3 · net10.0-windows)"]
        Views["Views & Controls (XAML · x:Bind · SettingsCard)"]
        Tray["System Tray / Quick Flyout (H.NotifyIcon.WinUI)"]
        VMs["ViewModels (CommunityToolkit.Mvvm)"]
        DI["Composition Root (DI Container)"]
        Views --> VMs
        Tray --> VMs
    end

    subgraph Audio["src/SimpleAudio.Audio.Windows (net10.0-windows)"]
        Wasapi["WASAPI / CoreAudio Adapter (NAudio 3)"]
        Asio["ASIO Adapter (Optional)"]
        Meter["Real-Time Peak Metering"]
        Clock["Master Clock & USB Recovery"]
    end

    subgraph Core["src/SimpleAudio.Core (net10.0 · Pure)"]
        Ports["Abstractions / Ports (Segregated Interfaces)"]
        Domain["Models & Routing State (No NxM Matrix)"]
        Profiles["Profiles & Snapshots (JSON)"]
    end

    Tests["tests/SimpleAudio.Core.Tests (xUnit · net10.0)"]

    VMs --> Ports
    VMs --> Domain
    DI --> App
    DI --> Audio
    DI --> Core
    Audio --> Ports
    Audio --> Domain
    Tests --> Core
```

### Dependency Rules (Strict)
1. **`SimpleAudio.Core`** has zero references to WinUI, NAudio, or Windows APIs. It is 100% cross-platform and unit-testable via `dotnet test`.
2. **`SimpleAudio.Audio.Windows`** implements ports from `SimpleAudio.Core.Abstractions` using WASAPI/CoreAudio/ASIO. It never references Views or ViewModels.
3. **`SimpleAudio.App`** wires all dependencies inside a single **Composition Root** (`App.xaml.cs`), exposes the native Windows 11 UI via **MVVM**, and interacts exclusively with `SimpleAudio.Core` contracts.

---

## 2. Architecture & Design Patterns Catalog

Every pattern addresses a concrete requirement of a desktop real-time audio manager without speculative over-engineering:

| Pattern | Location | Problem Solved |
| :--- | :--- | :--- |
| **Ports & Adapters (Hexagonal)** | `SimpleAudio.Core/Abstractions` ↔ `SimpleAudio.Audio.Windows` | Decouples domain and UI from COM/WASAPI/NAudio, enabling fast in-memory fake tests and swappable audio backends. |
| **Strict MVVM** | `SimpleAudio.App/Views` ↔ `ViewModels` | Separates native XAML (`{x:Bind}`, `SettingsCard`) from presentation logic using `CommunityToolkit.Mvvm` (`[ObservableProperty]`, `[RelayCommand]`). |
| **Composition Root (DI)** | `SimpleAudio.App/App.xaml.cs` + `Services/` | Centralizes object graph wiring and lifetimes (`Singleton` for audio engine/state; `Transient` for pages/dialogs), avoiding the Service Locator antipattern. |
| **Immutable Snapshot + Atomic Swap** | `SimpleAudio.Core/Routing` ↔ `SimpleAudio.Audio.Windows` | Publishes direct routing state (`SourceId → {A1, A2, B1}`) and gains as immutable snapshots read via `Volatile.Read` on the audio thread with zero locks. |
| **Bounded Channel (Backpressure)** | `SimpleAudio.Audio.Windows/Metering` → `SimpleAudio.App` | Transfers live peak levels through atomic slots or bounded `Channel<MeterFrame>` (`DropOldest`), ensuring slow UI frames never stall audio playback. |
| **Strategy** | `SimpleAudio.Audio.Windows` (`Wasapi/`, `Asio/`, `Clock/`) | Encapsulates driver backends (`WASAPI Shared`, `WASAPI Exclusive`, `ASIO`, `Virtual`) and clock sync modes (`Soft` vs `Strict`) cleanly without scattered `switch` blocks. |
| **Memento / Snapshot** | `SimpleAudio.Core/Profiles` | Captures and restores complete mixer state (volumes, mutes, `A1/A2/B1` routes, master clock) into JSON profiles using `System.Text.Json` Source Generation. |
| **Operation Result (`OperationResult<T>`)** | Audio and profile ports | Represents expected hardware/OS failures (USB unplugged, device busy in exclusive mode, invalid profile file) explicitly without throwing exceptions for control flow. |

---

## 3. Real-Time Concurrency & Data Flow Model

Preventing audio dropouts, clicks, and UI freezes requires strictly isolating the audio callback thread from GC allocations, locks, and UI marshaling:

```mermaid
sequenceDiagram
    participant UI as UI Thread (WinUI DispatcherQueue)
    participant Ctrl as Control Thread (Services / DI)
    participant State as Atomic Snapshot (Lock-Free)
    participant Audio as Audio Thread (WASAPI / ASIO Pro-Audio)

    UI->>Ctrl: Command (e.g. ToggleRoute Mic -> B1)
    Ctrl->>State: Build new immutable RoutingSnapshot
    Ctrl->>State: Interlocked.Exchange(ref _current, snapshot)
    Ctrl-->>UI: Notify state change (DispatcherQueue)

    loop Every audio buffer (e.g. 5.3 ms · 0 allocs · 0 locks)
        Audio->>State: Volatile.Read(ref _current)
        Audio->>Audio: Mix with Span<float> + smooth gain ramping
        Audio->>State: Write latest peak values (Volatile.Write)
    end

    loop UI Timer (30-60 FPS)
        UI->>State: Read peak snapshot
        UI->>UI: Update level bars (3px System Accent)
    end
```

---

## 4. Core Ports Map (`SimpleAudio.Core/Abstractions`)

Following the **Interface Segregation Principle (ISP)**, contracts are split by focused capability rather than a monolithic interface:

- **`IDeviceDiscoveryService`**: enumerates physical/virtual devices and raises hot-plug USB connect/disconnect notifications.
- **`IAudioSessionService`**: discovers and controls active Windows application audio sessions (browsers, Discord, Spotify, games).
- **`IRoutingController`**: toggles direct output destinations (`A1`, `A2`, `B1`) per source and computes effective signal routes.
- **`IVolumeController`**: manages perceptual volume (`0–100`), per-channel mute, output `Solo`, and global `Mute All`.
- **`IMasterClockService`**: queries/assigns the active master clock device, sample rate, buffer size, and dropout counter.
- **`IAudioMeterFeed`**: exposes real-time peak level readings for sources and outputs without WinUI coupling.
- **`IProfileStore`**: saves, loads, and applies JSON profiles atomically (`temp file → replace`).
- **`IUiDispatcher`**: minimal abstraction to marshal UI updates cleanly and keep ViewModels unit-testable.

---

## 5. Architecture Decision Records (ADRs)

### ADR-001 — Unpackaged WinUI 3 (`WindowsPackageType=None`) on .NET 10
- **Decision:** Configure `SimpleAudio.App` as an unpackaged WinUI 3 app targeting `net10.0-windows10.0.26100.0` (minimum Windows 11 22H2 `10.0.22621.0`).
- **Rationale:** Simplifies local debugging (`dotnet run` / `F5`), direct access to WASAPI/ASIO hardware, system tray integration (`H.NotifyIcon.WinUI`), and startup registration while retaining full `MicaBackdrop`, `SettingsCard`, and `ThemeResource` support.

### ADR-002 — Direct Destination Routing Instead of an NxM Matrix
- **Decision:** Model routing as an explicit `SourceId → IReadOnlySet<OutputBusId>` (`A1`, `A2`, `B1`) relationship instead of an NxM channel crosspoint grid.
- **Rationale:** Preserves the practical multi-output flexibility inspired by VB-Audio Matrix (routing voice, music, system, and stream independently) while eliminating matrix complexity.

### ADR-003 — Strict `SimpleAudio.Core` (`net10.0`) Isolation
- **Decision:** Keep all domain logic, invariants (single master clock, `Solo` semantics, `% ↔ dB ↔ linear` math), and profile persistence inside `SimpleAudio.Core` with zero Windows dependencies.
- **Rationale:** Enables fast cross-platform unit testing (`dotnet test` on Windows, Linux, and CI) and enforces clean SOLID boundaries.

### ADR-004 — 100% Native Windows 11 Identity Without External Branding
- **Decision:** Zero logos, zero visible application title, zero empty top title bar strip (`ExtendsContentIntoTitleBar = true`), and exclusive use of dynamic Windows system resources (inherited `RequestedTheme` + `SystemAccentColor`).
- **Rationale:** Ensures the application blends seamlessly with built-in *Windows 11 Settings* and *Volume mixer*.

### ADR-005 — Real-Time Audio Safety (Zero-Alloc / Lock-Free)
- **Decision:** Isolate audio callbacks completely from heap allocations, locks, and UI calls via atomic snapshot swaps and decoupled peak reads.
- **Rationale:** Prevents dropouts, clicks, and latency spikes even under heavy CPU or gaming load.

---

## 6. Solution Folder Layout

```text
simple-audio/
├── AGENTS.md                          # Lightweight AI agent index
├── SimpleAudio.slnx                   # .NET 10 solution (x64 / ARM64)
├── global.json                        # Pins .NET 10 SDK
├── Directory.Build.props              # Shared compiler and analyzer settings
├── Directory.Packages.props           # Central Package Management (NuGet versions)
├── .editorconfig                      # Executable Roslyn C# & XAML style rules
├── docs/
│   ├── ARCHITECTURE.md                # This document
│   ├── conventions/                   # On-demand guides (.NET/SOLID, WinUI 3, Audio, Testing)
│   └── stitch/                        # Interactive prototype, prompts, and visual references
├── src/
│   ├── SimpleAudio.Core/              # Models/, Routing/, Profiles/, Abstractions/
│   ├── SimpleAudio.Audio.Windows/     # Wasapi/, Asio/, Metering/, Clock/
│   └── SimpleAudio.App/               # Views/, ViewModels/, Controls/, Tray/, Services/
└── tests/
    └── SimpleAudio.Core.Tests/        # xUnit unit tests for the domain core
```
