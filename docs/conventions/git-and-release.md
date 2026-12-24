---
description: Git workflow, branching, Conventional Commits, Changesets, local Git hooks, CI gates, and automated Velopack releases.
---

# Repository, Git, Changesets & Velopack Release Conventions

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

## 3. Changesets & Local Git Hooks (`.changesets/` + `.githooks/`)

SimpleAudio uses a zero-dependency **Changesets** workflow powered by [`scripts/versioning.py`](../../scripts/versioning.py):

- **Adding a changeset manually:**
  ```bash
  # Linux / WSL / Git Bash
  ./scripts/new-changeset.sh patch "Fix slider volume glitch on Windows 11"

  # Windows PowerShell
  .\scripts\new-changeset.ps1 minor "Add per-app multi-output mirroring"
  ```
- **Enabling repository Git hooks (one-time per clone):**
  ```bash
  # Interactive prompt on push/merge (default)
  ./scripts/install-hooks.sh

  # Fully automatic changeset creation & push without prompting
  ./scripts/install-hooks.sh --auto-bump
  ```
  *(On Windows PowerShell: `.\scripts\install-hooks.ps1` or `.\scripts\install-hooks.ps1 -AutoBump`.)*
- **How the hooks behave:**
  - **`.githooks/pre-push`**: checks every push (direct commits or merged branches) for either a `.changesets/*.md` file or an explicit `<Version>` bump in `SimpleAudio.App.csproj`. If missing:
    - With `simpleaudio.autoBump=true` (or `AUTO_VERSION_BUMP=1`), automatically derives the SemVer bump from Conventional Commits (`!:` / `BREAKING CHANGE:` → `major`, `feat` → `minor`, otherwise `patch`), creates and commits the changeset, and pushes automatically.
    - Otherwise prompts interactively (`[Y=suggested / p=patch / m=minor / M=major / n=cancel]`) and auto-commits + pushes when approved.
  - **`.githooks/post-merge`**: runs after local `git merge` and offers (or auto-creates when `simpleaudio.autoBump=true`) a changeset if the merged branch did not include one.

---

## 4. Pull Requests & CI Quality Gates

- Every PR should use [`.github/PULL_REQUEST_TEMPLATE.md`](../../.github/PULL_REQUEST_TEMPLATE.md).
- Automated CI ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) runs on `windows-latest` and enforces:
  1. `dotnet build` across `SimpleAudio.Core`, `SimpleAudio.Audio.Windows`, and `SimpleAudio.App` (`x64`) with **`-p:TreatWarningsAsErrors=true`**.
  2. `dotnet test` across `tests/SimpleAudio.Core.Tests` with 100% pass rate.
  3. **`changeset-check`** on PRs verifying a changeset, explicit `<Version>` bump, or releasable Conventional Commit.
- Code ownership is tracked in [`.github/CODEOWNERS`](../../.github/CODEOWNERS); dependencies are updated weekly via [`.github/dependabot.yml`](../../.github/dependabot.yml).

---

## 5. Automatic Versioning & Velopack Releases on `main`

- Releases strictly follow **SemVer 2.0** (`vMAJOR.MINOR.PATCH`). Never use 4-part versions (`1.0.0.0`).
- **Version alignment invariant:** `Velopack` in [`Directory.Packages.props`](../../Directory.Packages.props) and `VELOPACK_VERSION` in [`.github/workflows/release.yml`](../../.github/workflows/release.yml) **must always match** (`1.2.161`).
- **Automated flow on every push or PR merge into `main`:**
  1. [`.github/workflows/auto-version.yml`](../../.github/workflows/auto-version.yml) runs `python3 scripts/versioning.py apply --auto-from-commits`.
  2. It consumes all pending `.changesets/*.md` files (selecting the highest bump: `major` > `minor` > `patch`) — or falls back to inferring the bump from Conventional Commits when a PR/commit was merged without a changeset.
  3. It updates `<Version>` in `src/SimpleAudio.App/SimpleAudio.App.csproj`, prepends entries to [`CHANGELOG.md`](../../CHANGELOG.md), commits `chore(release): vX.Y.Z [skip ci]`, and pushes tag `vX.Y.Z`.
  4. Immediately chains into [`.github/workflows/release.yml`](../../.github/workflows/release.yml) via `workflow_call`, which publishes a self-contained `win-x64` build, downloads the previous release for delta patches, packs `SimpleAudio-win-Setup.exe` via `vpk pack`, and publishes the GitHub Release via `vpk upload github`.
- Manual releases remain supported via pushing a `v*.*.*` tag or triggering **Actions → Release (Velopack) → Run workflow**.

---

## 6. Repository Hygiene & Security

- Keep the repository **private** unless explicitly promoted to public by the owner.
- **Never commit:** build outputs (`bin/`, `obj/`, `publish/`, `Releases/`), installers (`*.exe`, `*.nupkg`, `*.msix`), local logs (`crash.log`), `.env` files, or signing certificates (`*.pfx`, `*.cer`, `*.snk`).
- Store signing certificates or tokens exclusively in **GitHub Actions Secrets**.
