param(
    [switch]$AutoBump
)

$ErrorActionPreference = "Stop"

$repoRoot = (git rev-parse --show-toplevel).Trim()
git -C $repoRoot config core.hooksPath .githooks

if ($AutoBump) {
    git -C $repoRoot config simpleaudio.autoBump true
    Write-Host "Configured .githooks with automatic changeset bumping enabled (simpleaudio.autoBump=true)."
} else {
    Write-Host "Configured .githooks (interactive changeset check on push & merge)."
    Write-Host "Tip: run '.\scripts\install-hooks.ps1 -AutoBump' to auto-create changesets without prompting."
}
