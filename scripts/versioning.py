#!/usr/bin/env python3
"""
Lightweight, zero-dependency Changesets & SemVer automation engine for SimpleAudio.

Commands:
  check   --base <sha> --head <sha> [--json]
  create  --bump <patch|minor|major> --summary "<text>" [--slug "<slug>"]
  apply   [--auto-from-commits] [--dry-run] [--github-output <path>]
"""

from __future__ import annotations

import argparse
import datetime
import json
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent.parent
APP_CSPROJ = ROOT_DIR / "src" / "SimpleAudio.App" / "SimpleAudio.App.csproj"
CHANGESETS_DIR = ROOT_DIR / ".changesets"
CHANGELOG_FILE = ROOT_DIR / "CHANGELOG.md"
README_NAME = "README.md"

ZERO_SHA = "0" * 40
SEMVER_RE = re.compile(r"^(?P<major>\d+)\.(?P<minor>\d+)\.(?P<patch>\d+)(?:-(?P<pre>[0-9A-Za-z.-]+))?$")
VERSION_TAG_RE = re.compile(r"(<Version>)([^<]+)(</Version>)")
FRONTMATTER_BUMP_RE = re.compile(r"^bump:\s*(patch|minor|major)\s*$", re.MULTILINE | re.IGNORECASE)
CONVENTIONAL_HEADER_RE = re.compile(
    r"^(?P<type>[a-z]+)(?:\([^)]+\))?(?P<breaking>!)?:\s*(?P<desc>.+)$"
)

BUMP_PRIORITY: dict[str, int] = {
    "none": 0,
    "patch": 1,
    "minor": 2,
    "major": 3,
}

PATCH_COMMIT_TYPES = frozenset({"fix", "perf", "refactor", "revert"})
MINOR_COMMIT_TYPES = frozenset({"feat"})


def run_git(args: list[str], check: bool = True) -> str:
    result = subprocess.run(
        ["git", *args],
        cwd=ROOT_DIR,
        capture_output=True,
        text=True,
        check=False,
    )
    if check and result.returncode != 0:
        raise RuntimeError(f"git {' '.join(args)} failed: {result.stderr.strip()}")
    return result.stdout.strip()


def read_csproj_version(content: str | None = None) -> str:
    text = APP_CSPROJ.read_text(encoding="utf-8") if content is None else content
    match = VERSION_TAG_RE.search(text)
    if not match:
        raise RuntimeError(f"Could not find <Version> element in {APP_CSPROJ}")
    return match.group(2).strip()


def parse_semver(version: str) -> tuple[int, int, int, str | None]:
    match = SEMVER_RE.match(version.strip().lstrip("v"))
    if not match:
        raise ValueError(f"Invalid semantic version: '{version}'")
    return (
        int(match.group("major")),
        int(match.group("minor")),
        int(match.group("patch")),
        match.group("pre"),
    )


def compare_semver(left: str, right: str) -> int:
    l_maj, l_min, l_pat, l_pre = parse_semver(left)
    r_maj, r_min, r_pat, r_pre = parse_semver(right)
    if (l_maj, l_min, l_pat) != (r_maj, r_min, r_pat):
        return -1 if (l_maj, l_min, l_pat) < (r_maj, r_min, r_pat) else 1
    if l_pre == r_pre:
        return 0
    if l_pre is None:
        return 1
    if r_pre is None:
        return -1
    return -1 if l_pre < r_pre else 1


def bump_semver(current: str, bump: str) -> str:
    major, minor, patch, _ = parse_semver(current)
    if bump == "major":
        return f"{major + 1}.0.0"
    if bump == "minor":
        return f"{major}.{minor + 1}.0"
    if bump == "patch":
        return f"{major}.{minor}.{patch + 1}"
    raise ValueError(f"Unsupported bump level: '{bump}'")


def list_pending_changesets() -> list[Path]:
    if not CHANGESETS_DIR.exists():
        return []
    return sorted(
        p for p in CHANGESETS_DIR.glob("*.md")
        if p.name.lower() != README_NAME.lower() and p.is_file()
    )


def parse_changeset(path: Path) -> tuple[str, str]:
    raw = path.read_text(encoding="utf-8").strip()
    parts = raw.split("---", 2)
    if len(parts) < 3 or parts[0].strip():
        raise ValueError(f"Changeset '{path.name}' is missing valid YAML frontmatter (--- bump: patch|minor|major ---).")

    frontmatter = parts[1]
    body = parts[2].strip()
    match = FRONTMATTER_BUMP_RE.search(frontmatter)
    if not match:
        raise ValueError(f"Changeset '{path.name}' must declare 'bump: patch|minor|major' in frontmatter.")

    bump = match.group(1).lower()
    summary = body if body else path.stem.replace("-", " ")
    return bump, summary


def highest_bump(levels: list[str]) -> str:
    best = "none"
    for level in levels:
        if BUMP_PRIORITY.get(level, 0) > BUMP_PRIORITY[best]:
            best = level
    return best


def get_latest_version_tag() -> str | None:
    raw = run_git(["tag", "--list", "v*.*.*", "--sort=-v:refname"], check=False)
    if not raw:
        return None
    for line in raw.splitlines():
        candidate = line.strip()
        if SEMVER_RE.match(candidate.lstrip("v")):
            return candidate
    return None


def get_commits_in_range(base_ref: str | None, head_ref: str = "HEAD") -> list[tuple[str, str]]:
    rev_range = f"{base_ref}..{head_ref}" if base_ref and base_ref != ZERO_SHA else head_ref
    output = run_git(["log", "--no-merges", "--format=%s%x1f%b%x1e", rev_range], check=False)
    if not output:
        return []

    commits: list[tuple[str, str]] = []
    for record in output.split("\x1e"):
        record = record.strip()
        if not record:
            continue
        pieces = record.split("\x1f", 1)
        subject = pieces[0].strip()
        body = pieces[1].strip() if len(pieces) > 1 else ""
        if (
            subject.startswith("chore(release):")
            or subject.startswith("chore(changeset):")
            or "[skip ci]" in subject
        ):
            continue
        commits.append((subject, body))
    return commits


def infer_bump_from_commits(commits: list[tuple[str, str]]) -> tuple[str, list[str]]:
    levels: list[str] = []
    notes: list[str] = []

    for subject, body in commits:
        has_breaking_footer = "BREAKING CHANGE:" in body or "BREAKING-CHANGE:" in body
        match = CONVENTIONAL_HEADER_RE.match(subject)
        if match:
            commit_type = match.group("type")
            is_breaking = bool(match.group("breaking")) or has_breaking_footer
            desc = match.group("desc").strip()
            if is_breaking:
                levels.append("major")
                notes.append(f"Breaking: {desc}")
            elif commit_type in MINOR_COMMIT_TYPES:
                levels.append("minor")
                notes.append(desc)
            elif commit_type in PATCH_COMMIT_TYPES:
                levels.append("patch")
                notes.append(desc)
        elif has_breaking_footer:
            levels.append("major")
            notes.append(subject)

    return highest_bump(levels), notes


def list_committed_changesets(ref: str = "HEAD") -> list[str]:
    raw = run_git(["ls-tree", "--name-only", ref, ".changesets/"], check=False)
    if not raw:
        return []
    return sorted(
        line.strip()
        for line in raw.splitlines()
        if line.strip().endswith(".md") and not line.strip().lower().endswith("/readme.md")
    )
def read_git_file_at_ref(ref: str, rel_path: str) -> str | None:
    result = subprocess.run(
        ["git", "show", f"{ref}:{rel_path}"],
        cwd=ROOT_DIR,
        capture_output=True,
        text=True,
        check=False,
    )
    if result.returncode != 0:
        return None
    return result.stdout


def get_changed_files(base_ref: str | None, head_ref: str = "HEAD") -> list[str]:
    if base_ref and base_ref != ZERO_SHA:
        raw = run_git(["diff", "--name-only", f"{base_ref}..{head_ref}"], check=False)
    else:
        raw = run_git(["diff-tree", "--no-commit-id", "--name-only", "-r", "--root", head_ref], check=False)
    return [line.strip() for line in raw.splitlines() if line.strip()]


def slugify(text: str) -> str:
    slug = re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")
    return slug[:48] or "update"


def create_changeset_file(bump: str, summary: str, custom_slug: str | None = None) -> Path:
    if bump not in ("patch", "minor", "major"):
        raise ValueError(f"Invalid bump '{bump}'. Expected patch, minor, or major.")
    CHANGESETS_DIR.mkdir(parents=True, exist_ok=True)
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%d%H%M%S")
    slug = slugify(custom_slug or summary)
    path = CHANGESETS_DIR / f"{stamp}-{slug}.md"
    counter = 1
    while path.exists():
        path = CHANGESETS_DIR / f"{stamp}-{slug}-{counter}.md"
        counter += 1

    content = f"---\nbump: {bump}\n---\n\n{summary.strip()}\n"
    path.write_text(content, encoding="utf-8")
    return path


def update_csproj_version(new_version: str) -> None:
    text = APP_CSPROJ.read_text(encoding="utf-8")
    updated, count = VERSION_TAG_RE.subn(rf"\g<1>{new_version}\g<3>", text, count=1)
    if count == 0:
        raise RuntimeError(f"Failed to update <Version> in {APP_CSPROJ}")
    APP_CSPROJ.write_text(updated, encoding="utf-8")


def prepend_changelog(new_version: str, bump: str, entries: list[str]) -> None:
    today = datetime.date.today().isoformat()
    clean_entries = entries if entries else ["Maintenance release."]
    bullet_lines = "\n".join(f"- {entry}" for entry in clean_entries)
    section = f"## [{new_version}] - {today} ({bump})\n\n{bullet_lines}\n"

    header = "# Changelog\n\nAll notable changes to SimpleAudio are documented in this file.\n\n"
    if CHANGELOG_FILE.exists():
        existing = CHANGELOG_FILE.read_text(encoding="utf-8")
        marker = "\n## ["
        idx = existing.find(marker)
        if idx != -1:
            updated = existing[:idx] + "\n" + section + existing[idx:]
        else:
            updated = existing.rstrip() + "\n\n" + section
    else:
        updated = header + section

    CHANGELOG_FILE.write_text(updated, encoding="utf-8")


def write_github_output(output_path: str | None, values: dict[str, str]) -> None:
    if not output_path:
        return
    with open(output_path, "a", encoding="utf-8") as fh:
        for key, value in values.items():
            fh.write(f"{key}={value}\n")


def cmd_check(args: argparse.Namespace) -> int:
    base = args.base if args.base and args.base != ZERO_SHA else None
    head = args.head or "HEAD"

    changed_files = get_changed_files(base, head)
    committed_changesets = list_committed_changesets(head)
    added_changesets = [
        f for f in changed_files
        if f.startswith(".changesets/") and f.endswith(".md") and not f.lower().endswith("/readme.md")
    ]

    rel_csproj = APP_CSPROJ.relative_to(ROOT_DIR).as_posix()
    head_csproj = read_git_file_at_ref(head, rel_csproj)
    base_csproj = read_git_file_at_ref(base, rel_csproj) if base else None

    head_version = read_csproj_version(head_csproj) if head_csproj else read_csproj_version()
    base_version = read_csproj_version(base_csproj) if base_csproj else None
    version_bumped = bool(base_version and compare_semver(head_version, base_version) > 0)

    commits = get_commits_in_range(base, head)
    inferred_bump, commit_notes = infer_bump_from_commits(commits)

    has_changeset = bool(added_changesets or committed_changesets)
    has_only_release_or_empty = len(commits) == 0
    requires_bump = not has_only_release_or_empty and not has_changeset and not version_bumped

    suggested_bump = inferred_bump if inferred_bump != "none" else "patch"
    suggested_summary = commit_notes[0] if commit_notes else (commits[0][0] if commits else "Update SimpleAudio")

    payload = {
        "hasChangeset": has_changeset,
        "versionBumped": version_bumped,
        "requiresBump": requires_bump,
        "headVersion": head_version,
        "baseVersion": base_version or "",
        "suggestedBump": suggested_bump,
        "suggestedSummary": suggested_summary,
        "inferredBump": inferred_bump,
        "commitCount": len(commits),
    }

    if args.json:
        print(json.dumps(payload))
    else:
        status = "NEEDS_VERSION_BUMP" if requires_bump else "OK"
        print(f"status={status} version={head_version} suggested={suggested_bump}")

    return 2 if requires_bump else 0


def cmd_create(args: argparse.Namespace) -> int:
    path = create_changeset_file(args.bump.lower(), args.summary, args.slug)
    print(path.relative_to(ROOT_DIR).as_posix())
    return 0


def cmd_apply(args: argparse.Namespace) -> int:
    current_version = read_csproj_version()
    latest_tag = get_latest_version_tag()
    latest_tag_version = latest_tag.lstrip("v") if latest_tag else None

    changeset_files = list_pending_changesets()
    changeset_bumps: list[str] = []
    changelog_entries: list[str] = []

    for cs_file in changeset_files:
        bump, summary = parse_changeset(cs_file)
        changeset_bumps.append(bump)
        for line in summary.splitlines():
            cleaned = line.strip().lstrip("-* ").strip()
            if cleaned:
                changelog_entries.append(cleaned)

    selected_bump = highest_bump(changeset_bumps)
    manual_bump_ahead = bool(latest_tag_version and compare_semver(current_version, latest_tag_version) > 0)

    if selected_bump == "none" and not manual_bump_ahead and args.auto_from_commits:
        commits = get_commits_in_range(latest_tag, "HEAD")
        inferred, notes = infer_bump_from_commits(commits)
        selected_bump = inferred
        changelog_entries.extend(notes)

    # First release ever when no tag exists yet and either changesets exist or initial publish is requested.
    if latest_tag_version is None and selected_bump == "none" and not args.initial_release:
        write_github_output(args.github_output, {"bumped": "false", "version": current_version})
        print(f"No pending changesets or releasable commits found (version stays {current_version}).")
        return 0

    if manual_bump_ahead and selected_bump == "none":
        next_version = current_version
        effective_bump = "manual"
        if not changelog_entries:
            commits = get_commits_in_range(latest_tag, "HEAD")
            _, notes = infer_bump_from_commits(commits)
            changelog_entries.extend(notes or [s for s, _ in commits[:5]])
    elif selected_bump != "none":
        base_ver = current_version
        if latest_tag_version and compare_semver(latest_tag_version, base_ver) > 0:
            base_ver = latest_tag_version
        next_version = current_version if (latest_tag_version is None and args.initial_release) else bump_semver(base_ver, selected_bump)
        effective_bump = selected_bump
    else:
        write_github_output(args.github_output, {"bumped": "false", "version": current_version})
        print(f"No version bump required (version stays {current_version}).")
        return 0

    if not args.dry_run:
        if next_version != current_version:
            update_csproj_version(next_version)
        prepend_changelog(next_version, effective_bump, changelog_entries)
        for cs_file in changeset_files:
            cs_file.unlink()

    write_github_output(
        args.github_output,
        {
            "bumped": "true",
            "version": next_version,
            "tag": f"v{next_version}",
            "bump_type": effective_bump,
        },
    )
    print(f"Version updated: {current_version} -> {next_version} ({effective_bump})")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="SimpleAudio Changesets & SemVer automation.")
    subparsers = parser.add_subparsers(dest="command", required=True)

    check_cmd = subparsers.add_parser("check", help="Check whether a push/PR includes a changeset or version bump.")
    check_cmd.add_argument("--base", default=None, help="Base commit SHA or ref.")
    check_cmd.add_argument("--head", default="HEAD", help="Head commit SHA or ref.")
    check_cmd.add_argument("--json", action="store_true", help="Emit machine-readable JSON.")
    check_cmd.set_defaults(func=cmd_check)

    create_cmd = subparsers.add_parser("create", help="Create a new .changesets/*.md file.")
    create_cmd.add_argument("--bump", required=True, choices=["patch", "minor", "major"])
    create_cmd.add_argument("--summary", required=True, help="Short release note summary.")
    create_cmd.add_argument("--slug", default=None, help="Optional filename slug.")
    create_cmd.set_defaults(func=cmd_create)

    apply_cmd = subparsers.add_parser("apply", help="Consume changesets, bump csproj version, and update CHANGELOG.md.")
    apply_cmd.add_argument("--auto-from-commits", action="store_true", help="Infer bump from Conventional Commits when no changeset files exist.")
    apply_cmd.add_argument("--initial-release", action="store_true", help="Allow initial tag publish using current csproj version.")
    apply_cmd.add_argument("--dry-run", action="store_true", help="Preview version bump without modifying files.")
    apply_cmd.add_argument("--github-output", default=os.environ.get("GITHUB_OUTPUT"), help="Path to GITHUB_OUTPUT file.")
    apply_cmd.set_defaults(func=cmd_apply)

    return parser


def main() -> int:
    parser = build_parser()
    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
