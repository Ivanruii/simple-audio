#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [[ $# -ge 2 ]]; then
  BUMP="$1"
  shift
  SUMMARY="$*"
else
  read -r -p "Bump type [patch/minor/major] (default: patch): " BUMP
  BUMP="${BUMP:-patch}"
  read -r -p "Short changelog summary: " SUMMARY
  if [[ -z "${SUMMARY// }" ]]; then
    echo "Error: summary cannot be empty." >&2
    exit 1
  fi
fi

CREATED="$(python3 "$SCRIPT_DIR/versioning.py" create --bump "$BUMP" --summary "$SUMMARY")"
echo "Created changeset: $CREATED"
