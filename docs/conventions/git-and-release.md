---
description: Git workflow, branching, Conventional Commits, pull request hygiene, CI gates, and Velopack release conventions.
---

# Repository, Git & Velopack Release Conventions

---

## 1. Branching Strategy

- **`main`** is the single protected integration branch and must always stay green (0 errors, 0 warnings, all unit tests passing).
- Create short-lived working branches from `main` using descriptive kebab-case names:
  - `feat/<short-topic>` — new user-facing capability or audio engine feature
  - `fix/<short-topic>` — bug fix or stability patch
  - `refactor/<short-topic>` — internal cleanup with no behavior change
  - `docs/<short-topic>` — architecture or convention documentation updates
  - `ci/<short-topic>` — GitHub Actions, Velopack packaging, or tooling updates
  - `chore/<short-topic>` — dependency bumps or repository maintenance
- Prefer **Squash and merge** (or clean linear rebase) into `main` so history remains atomic and bisectable. Delete merged feature branches immediately.

---

## 2. Conventional Commits

Every commit message must follow **Conventional Commits** in English:

```text
<type>(<scope>): <imperative lowercase summary>
```

- **Allowed types:** `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `ci`, `chore`, `build`, `revert`.
- **Standard scopes:** `core`, `audio`, `app`, `tests`, `ci`, `release`, `docs`, `deps`, `repo`.
- **Examples:**
  - `feat(audio): add Windows 11 per-process loopback mirroring`
  - `fix(app): prevent nested ItemsRepeater crash when filtering sources`
  - `ci(release): publish Windows x64 Velopack installer on version tags`
  - `chore(deps): bump Velopack and vpk CLI to 1.2.161`

---

## 3. Pull Requests & CI Quality Gates

- Every change to `main` (except emergency hotfixes) should open a Pull Request using [`.github/PULL_REQUEST_TEMPLATE.md`](../../.github/PULL_REQUEST_TEMPLATE.md).
- Automated CI ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) runs on `windows-latest` and enforces:
  1. `dotnet build` across `SimpleAudio.Core`, `SimpleAudio.Audio.Windows`, and `SimpleAudio.App` (`x64`) with **`-p:TreatWarningsAsErrors=true`**.
  2. `dotnet test` across `tests/SimpleAudio.Core.Tests` with 100% pass rate.
- Code ownership is tracked in [`.github/CODEOWNERS`](../../.github/CODEOWNERS); NuGet and GitHub Actions updates are managed weekly via [`.github/dependabot.yml`](../../.github/dependabot.yml).

---

## 4. Semantic Versioning & Velopack Releases

- Releases strictly follow **SemVer 2.0** (`vMAJOR.MINOR.PATCH`, optional pre-release suffix `vMAJOR.MINOR.PATCH-beta.1`). Never use 4-part versions (`1.0.0.0`) because Velopack requires 3-part SemVer.
- **Version alignment invariant:** the `Velopack` NuGet version in [`Directory.Packages.props`](../../Directory.Packages.props) and `VELOPACK_VERSION` in [`.github/workflows/release.yml`](../../.github/workflows/release.yml) **must always match** to prevent manifest/delta incompatibilities.
- **How to publish a release:**
  1. Ensure `main` passes CI completely.
  2. Either push an annotated SemVer tag:
     ```bash
     git tag -a v0.1.0 -m "Release v0.1.0"
     git push origin v0.1.0
     ```
     **or** trigger **Actions → Release (Velopack) → Run workflow** manually with the target version (`0.1.0`) and optional `prerelease` toggle.
  3. The workflow automatically runs tests, publishes a self-contained WinUI 3 `win-x64` build (`WindowsAppSDKSelfContained=true`), downloads the previous release baseline via `vpk download github` for delta patches, packs `SimpleAudio-win-Setup.exe` + `.nupkg` + `releases.win.json` via `vpk pack`, and publishes the GitHub Release via `vpk upload github`.

---

## 5. Repository Hygiene & Security

- Keep the repository **private** unless explicitly promoted to public by the owner.
- **Never commit:** build outputs (`bin/`, `obj/`, `publish/`, `Releases/`), installers (`*.exe`, `*.nupkg`, `*.msix`), local runtime logs (`crash.log`), `.env` files, or code-signing certificates (`*.pfx`, `*.cer`, `*.snk`).
- Store any future code-signing certificates or tokens exclusively in **GitHub Actions Secrets**, never in source files or workflow YAML.
