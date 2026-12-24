# AI Agent Index (`AGENTS.md`)

Native Windows 11 desktop audio manager in **.NET 10 + WinUI 3** with direct destination routing (`A1`/`A2`/`B1`, no NxM matrix).

## Non-Negotiable Rules
- **Design-first workflow:** If any change touches the UI or visual design, update [`docs/design/simple-audio.pen`](./docs/design/simple-audio.pen) first and wait for explicit user confirmation before writing or modifying code.
- **Native Windows 11 UI:** No logos, no visible app name, no empty top title bar strip (`ExtendsContentIntoTitleBar = true`), system `ThemeResource` / `SystemAccentColor` only.
- **Layer boundaries:** `SimpleAudio.Core` (`net10.0`, zero OS/UI deps) ← `SimpleAudio.Audio.Windows` (`NAudio`/WASAPI/ASIO, no WinUI) ← `SimpleAudio.App` (WinUI 3 MVVM, no direct COM/NAudio).
- **Packages & build:** Manage NuGet versions only in [`Directory.Packages.props`](./Directory.Packages.props). Keep 0 errors / 0 warnings under [`.editorconfig`](./.editorconfig).
- **No magic literals:** Never use inline magic strings or raw numeric/empty literals (including `0`, `0.0f`, `""`) directly in conditions or logic; always extract named constants or variables.
- **Language:** Code, comments, commits, tests, and docs in **English**; UI strings in `.resw` (`Strings/`).
- **Verify:** Run `dotnet build` / `dotnet test` for OS-supported projects before finishing.

## Documentation Index (Read Only What Applies to Your Task)

| Task / Area | Read Before Editing |
| :--- | :--- |
| Solution architecture, patterns, threading, ADRs | [`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md) |
| C# / .NET 10 style, SOLID, Clean Code, async, DI, logging | [`docs/conventions/dotnet-solid-clean-code.md`](./docs/conventions/dotnet-solid-clean-code.md) |
| WinUI 3, XAML (`{x:Bind}`), MVVM, Fluent 2, System Tray | [`docs/conventions/winui3-fluent-native.md`](./docs/conventions/winui3-fluent-native.md) |
| Real-time audio engine (WASAPI/ASIO, lock-free, COM, USB) | [`docs/conventions/audio-engine-realtime.md`](./docs/conventions/audio-engine-realtime.md) |
| Unit tests (xUnit), CPM packaging, commits, checklist | [`docs/conventions/testing-and-workflow.md`](./docs/conventions/testing-and-workflow.md) |
| Git workflow, branching, GitHub templates, Velopack releases | [`docs/conventions/git-and-release.md`](./docs/conventions/git-and-release.md) |
| Canonical UI design (pen.dev source of truth) | [`docs/design/simple-audio.pen`](./docs/design/simple-audio.pen) |
| Legacy UI design reference (Google Stitch archive) | [`docs/stitch/final/`](./docs/stitch/final/) |
