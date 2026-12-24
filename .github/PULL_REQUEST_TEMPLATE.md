## Summary
<!-- Briefly explain what changed and why. -->

## Layer Impact
- [ ] `SimpleAudio.Core` (`net10.0`, zero OS/UI dependencies)
- [ ] `SimpleAudio.Audio.Windows` (WASAPI / CoreAudio / ASIO)
- [ ] `SimpleAudio.App` (WinUI 3 MVVM)
- [ ] `tests/SimpleAudio.Core.Tests`
- [ ] Docs / CI / Packaging

## Verification
- [ ] `dotnet build` passes with **0 errors and 0 warnings** (`TreatWarningsAsErrors=true`)
- [ ] `dotnet test tests/SimpleAudio.Core.Tests` passes
- [ ] Verified visually/functionally on Windows 11 (if UI or audio engine changed)

## Conventions Checklist
- [ ] Layer dependency boundaries preserved (`App` → `Audio.Windows` → `Core`)
- [ ] No magic strings or raw numeric/empty literals in conditions or logic
- [ ] Native Windows 11 Fluent 2 UI only (`ThemeResource`, no logos, no hardcoded colors)
- [ ] NuGet versions managed exclusively in `Directory.Packages.props`
- [ ] Code, comments, tests, and docs written in English
