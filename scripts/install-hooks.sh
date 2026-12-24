#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(git rev-parse --show-toplevel)"
git -C "$REPO_ROOT" config core.hooksPath .githooks
chmod +x "$REPO_ROOT/.githooks/"* "$REPO_ROOT/scripts/"*.sh "$REPO_ROOT/scripts/versioning.py"

if [[ "${1:-}" == "--auto-bump" ]]; then
  git -C "$REPO_ROOT" config simpleaudio.autoBump true
  echo "Configured .githooks with automatic changeset bumping enabled (simpleaudio.autoBump=true)."
else
  echo "Configured .githooks (interactive changeset check on push & merge)."
  echo "Tip: run './scripts/install-hooks.sh --auto-bump' to auto-create changesets without prompting."
fi
