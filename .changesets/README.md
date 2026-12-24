# Changesets

Add a Markdown file in this directory whenever your changes should trigger a version bump and Velopack release upon merging into `main`.

## Quick Creation

```bash
# Linux / WSL / Git Bash
./scripts/new-changeset.sh patch "Fix slider volume glitch on Windows 11"

# Windows PowerShell
.\scripts\new-changeset.ps1 minor "Add per-app multi-output mirroring"
```

## Manual Format

Create `.changesets/<short-name>.md`:

```markdown
---
bump: patch
---

Short user-facing description of the change for CHANGELOG.md.
```

Allowed `bump` values:
- `patch` — bug fixes, stability improvements, internal refactors (`0.1.0` → `0.1.1`)
- `minor` — backwards-compatible new features (`0.1.0` → `0.2.0`)
- `major` — breaking changes (`0.1.0` → `1.0.0`)

Pending files here are consumed automatically by GitHub Actions when pushed or merged to `main`.
