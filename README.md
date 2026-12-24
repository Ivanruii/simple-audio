# SimpleAudio — Native Windows 11 Audio Manager (.NET 10 + WinUI 3)

A native Windows 11 desktop audio manager and mixer built with **.NET 10 + WinUI 3 (Fluent Design 2)**, inspired by **VB-Audio Matrix** capabilities but **radically simplified without an NxM routing matrix** (direct `A1`/`A2`/`B1` destination toggles per source), designed to look and feel **100% indistinguishable from built-in Windows 11 apps** (*Settings* and *Volume mixer*).

---

## Architecture & Repository Structure

- **[`SimpleAudio.slnx`](./SimpleAudio.slnx)** — .NET 10 solution (`x64` / `ARM64`) with 4 projects:
  - `src/SimpleAudio.Core` — Pure `net10.0` domain, lock-free routing snapshots, DSP ring buffer & gain smoother, JSON profile store (zero OS/UI dependencies).
  - `src/SimpleAudio.Audio.Windows` — Windows 11 WASAPI / CoreAudio / ASIO engine, per-app output routing (`AudioPolicyConfig`), Windows 11 per-process loopback multi-output mirroring, live 30 FPS metering, and startup registration.
  - `src/SimpleAudio.App` — WinUI 3 MVVM desktop shell (`MicaBackdrop`, custom `TitleBar`, `NavigationView`, `SettingsCard` / `SettingsExpander`, system tray Quick Sound Flyout, and `Velopack` bootstrapping).
  - `tests/SimpleAudio.Core.Tests` — xUnit unit test suite (runs cross-platform without audio hardware).
- **[`Directory.Build.props`](./Directory.Build.props)** & **[`Directory.Packages.props`](./Directory.Packages.props)** — Shared build properties and Central Package Management (`Microsoft.WindowsAppSDK`, `CommunityToolkit.WinUI.Controls.SettingsControls`, `CommunityToolkit.Mvvm`, `H.NotifyIcon.WinUI`, `NAudio`, `Velopack`).
- **[`AGENTS.md`](./AGENTS.md)** & **[`docs/conventions/`](./docs/conventions/)** — Minimal AI agent index linking to .NET 10, SOLID, Clean Code, WinUI 3, real-time audio, testing, and Git/Velopack release conventions.
- **[`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md)** — Hexagonal Architecture + MVVM blueprint, threading model, and ADRs.
- **[`.github/workflows/`](./.github/workflows/)** — Continuous Integration (`ci.yml`) and automated Velopack Windows x64 installer publishing (`release.yml`).

---

## Requirements (Windows 11 Build & Run)

- **Windows 11** (22H2 or newer, build `10.0.22621+`)
- **.NET 10 SDK** (`10.0.100+`)
- **Windows 11 SDK (10.0.26100)** (via Visual Studio WinUI workload or standalone SDK)

### Build & Run (Windows PowerShell)

```powershell
# Restore NuGet dependencies
dotnet restore SimpleAudio.slnx

# Build the solution for x64
dotnet build src/SimpleAudio.App/SimpleAudio.App.csproj -p:Platform=x64

# Run core domain unit tests
dotnet test tests/SimpleAudio.Core.Tests/SimpleAudio.Core.Tests.csproj

# Launch the app
dotnet run --project src/SimpleAudio.App/SimpleAudio.App.csproj -p:Platform=x64
```

### Publishing a Release (Velopack)

Pushing a SemVer tag (for example, `v0.1.0`) or running **Actions → Release (Velopack)** manually publishes a self-contained Windows x64 installer (`SimpleAudio-win-Setup.exe`) and delta update feed to GitHub Releases. See [`docs/conventions/git-and-release.md`](./docs/conventions/git-and-release.md) for full release rules.
