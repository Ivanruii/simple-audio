---
description: Unit testing conventions, package management rules, commit style, and completion checklist for AI coding agents.
---

# Testing, Packaging & AI Workflow Conventions

---

## 1. Testing Strategy (`tests/SimpleAudio.Core.Tests`)

- **Framework:** `xUnit` targeting `net10.0` (runs on Windows, Linux, and CI without real audio hardware).
- **Mandatory unit test coverage:**
  - Direct destination routing state (`Source → A1/A2/B1`), including `Mute`, `Solo`, global `Mute All`, and output-to-source highlighting.
  - Single `Master Clock` invariant and automatic fallback when the master device is disabled or disconnected.
  - Perceptual volume conversions (`%` ↔ `dB` ↔ linear gain) and clamping boundaries (`[0, 1]`).
  - JSON profile serialization, loading, and application (including resilience to missing devices or malformed JSON files).
  - ViewModels (once added) tested with lightweight in-memory fakes of `SimpleAudio.Core.Abstractions` ports.
- **Test naming:** `MethodOrBehavior_Scenario_ExpectedResult`
  - Example: `ToggleRoute_WhenOutputDisabled_DoesNotEmitSignalToOutput`
  - Example: `SetMasterClock_WhenNewOutputSelected_ClearsPreviousMasterFlag`
- **AAA structure:** clearly organize each test into Arrange, Act, Assert; keep tests deterministic, fast (< 50 ms), and free of `Thread.Sleep`.
- **Prefer lightweight fakes over brittle mocks:** implement small typed in-memory fakes for core ports (`FakeAudioEngine`, `InMemoryProfileStore`) for readability and refactor resilience.

---

## 2. Dependency & Build Management

- **Central Package Management (CPM) only:** declare NuGet package versions exclusively in [`Directory.Packages.props`](../../Directory.Packages.props). Never specify `Version="..."` on `<PackageReference>` inside `.csproj` files.
- **Keep dependencies minimal:** check whether `.NET 10 BCL`, `Windows App SDK`, or `CommunityToolkit` already provides the capability before adding a third-party package.
- **Zero warnings policy:** maintain **0 warnings** and **0 errors** under `.editorconfig` and Roslyn analyzers. Never add `#pragma warning disable` without an explicit justifying comment.

---

## 3. Commit Conventions

Use concise, atomic **Conventional Commits** in English:
- `feat(core): add direct destination routing state`
- `feat(app): implement native mixer page with SettingsExpander rows`
- `fix(audio): handle USB device invalidation without dropping active outputs`
- `refactor(core): extract perceptual volume curve converter`
- `test(core): add master clock fallback invariants`
- `docs(arch): document real-time audio threading model and ADRs`

---

## 4. AI Pre-Completion Checklist

Before marking any coding task complete:
1. If the task touched UI or visual design, was [`docs/design/simple-audio.pen`](../design/simple-audio.pen) updated first and explicitly confirmed by the user before coding?
2. Are project dependency boundaries (`Core`, `Audio.Windows`, `App`) strictly preserved?
3. Does the UI remain 100% native Windows 11 (no logos, no app name, no empty top strip, system `ThemeResource` only)?
4. Are audio paths free of allocations, blocking locks, and direct UI calls?
5. Are all conditions and domain logic free of magic strings and raw numeric/empty literals (using named constants/variables even for zero and empty values)?
6. Are domain/routing/profile changes covered by unit tests in `SimpleAudio.Core.Tests`?
7. Do all builds and tests executable in the current environment pass with 0 warnings?
