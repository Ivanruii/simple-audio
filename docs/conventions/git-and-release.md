---
description: Git workflow, branching, Conventional Commits, Release Please, CI gates, and automated Velopack releases.
---

# Repository, Git, Release Please & Velopack Release Conventions

---

## 1. Branching Strategy

- **`main`** is the single integration branch and must always stay green (0 errors, 0 warnings, all unit tests passing).
- Create short-lived working branches from `main` using descriptive kebab-case names:
  - `feat/<short-topic>` — new user-facing capability or audio engine feature
  - `fix/<short-topic>` — bug fix or stability patch
  - `refactor/<short-topic>` — internal cleanup with no behavior change
  - `docs/<short-topic>` — architecture or convention documentation updates
  - `ci/<short-topic>` — GitHub Actions, Velopack packaging, or tooling updates
  - `chore/<short-topic>` — dependency bumps or repository maintenance
- Prefer **Squash and merge** into `main` so history remains atomic and bisectable. Merged branches are deleted automatically on GitHub.

---

## 2. Conventional Commits

Every commit message must follow **Conventional Commits** in English:

```text
<type>(<scope>): <imperative lowercase summary>
```

- **Allowed types:** `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `ci`, `chore`, `build`, `revert`.
- **Standard scopes:** `core`, `audio`, `app`, `tests`, `ci`, `release`, `changeset`, `docs`, `deps`, `repo`.
- **Examples:**
  - `feat(audio): add Windows 11 per-process loopback mirroring`
  - `fix(app): prevent nested ItemsRepeater crash when filtering sources`
  - `ci(release): publish Windows x64 Velopack installer on version tags`
  - `chore(deps): bump Velopack and vpk CLI to 1.2.161`

---

## 3. Release Please (Versioning & Changelog)

SimpleAudio uses **[Release Please](https://github.com/googleapis/release-please-action)** configured via:

- [`release-please-config.json`](../../release-please-config.json) — `release-type: "simple"`, updating `<Version>` in `src/SimpleAudio.App/SimpleAudio.App.csproj` via the XML updater (`//Project/PropertyGroup/Version`) and maintaining [`CHANGELOG.md`](../../CHANGELOG.md).
- [`.release-please-manifest.json`](../../.release-please-manifest.json) — tracks the latest released SemVer version.

### How it works (single-merge flow)
1. Merge PRs or push commits following **Conventional Commits** (`feat:`, `fix:`, `feat!:` / `BREAKING CHANGE:`).
2. [`.github/workflows/release-please.yml`](../../.github/workflows/release-please.yml) opens/updates the Release PR, **auto-merges it (`--squash --delete-branch`)**, and immediately re-runs Release Please to create the `vX.Y.Z` tag and GitHub Release in the same workflow run.
3. It then chains into [`.github/workflows/release.yml`](../../.github/workflows/release.yml) via `workflow_call` to build and upload the Velopack installer and delta packages (`--merge`).

---

## 4. Pull Requests & CI Quality Gates

- Every PR should use [`.github/PULL_REQUEST_TEMPLATE.md`](../../.github/PULL_REQUEST_TEMPLATE.md).
- Automated CI ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) runs on `windows-latest` with NuGet caching, `paths-ignore` for docs/release metadata (`docs/**`, `CHANGELOG.md`, `.release-please-manifest.json`, `**.md`), and enforces:
  1. Single-graph `dotnet build` of `SimpleAudio.App` (`x64`, transitively building `SimpleAudio.Core` and `SimpleAudio.Audio.Windows`) with **`-p:TreatWarningsAsErrors=true`**.
  2. `dotnet test` across `tests/SimpleAudio.Core.Tests` with 100% pass rate.
- Code ownership is tracked in [`.github/CODEOWNERS`](../../.github/CODEOWNERS); dependencies are updated weekly via [`.github/dependabot.yml`](../../.github/dependabot.yml).

---

## 5. Automated Velopack Releases on `main`

- Releases strictly follow **SemVer 2.0** (`vMAJOR.MINOR.PATCH`). Never use 4-part versions (`1.0.0.0`).
- **Version alignment invariant:** `Velopack` in [`Directory.Packages.props`](../../Directory.Packages.props) and `VELOPACK_VERSION` in [`.github/workflows/release.yml`](../../.github/workflows/release.yml) **must always match** (`1.2.161`).
- **Unpackaged XAML resource invariant:** `<EnableMsixTooling>true</EnableMsixTooling>` is required in [`SimpleAudio.App.csproj`](../../src/SimpleAudio.App/SimpleAudio.App.csproj) for unpackaged `dotnet` CLI builds so the app `.pri` resource index is generated and published; both CI and release workflows fail if `SimpleAudio.App.pri` / `resources.pri` is missing.
- **Automated flow when merging a `feat:`/`fix:` PR into `main`:**
  1. [`.github/workflows/release-please.yml`](../../.github/workflows/release-please.yml) opens, squash-merges, and finalizes the Release PR, creating tag `vX.Y.Z` and the GitHub Release with generated notes.
  2. Immediately chains into [`.github/workflows/release.yml`](../../.github/workflows/release.yml) via `workflow_call`, which restores NuGet packages and `vpk` from cache, performs a single RID-aware restore (`-r win-x64`), publishes a lean self-contained `win-x64` build (`-p:DebugType=none -p:DebugSymbols=false`, skipping duplicate unit tests already run by PR CI), packs `SimpleAudio-win-Setup.exe` via `vpk pack`, and attaches the assets to the existing GitHub Release via `vpk upload github --merge --publish` (archiving workflow artifacts only on failure or `workflow_dispatch`).
- Manual releases remain supported via pushing a `v*.*.*` tag or triggering **Actions → Release (Velopack) → Run workflow**.

---

## 6. Repository Hygiene & Security

- Keep the repository **private** unless explicitly promoted to public by the owner.
- **Never commit:** build outputs (`bin/`, `obj/`, `publish/`, `Releases/`), installers (`*.exe`, `*.nupkg`, `*.msix`), local logs (`crash.log`), `.env` files, or signing certificates (`*.pfx`, `*.cer`, `*.snk`).
- Store signing certificates or tokens exclusively in **GitHub Actions Secrets**.
