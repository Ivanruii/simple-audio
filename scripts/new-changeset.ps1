param(
    [ValidateSet("patch", "minor", "major")]
    [string]$Bump,
    [string]$Summary
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($Bump)) {
    $inputBump = Read-Host "Bump type [patch/minor/major] (default: patch)"
    $Bump = if ([string]::IsNullOrWhiteSpace($inputBump)) { "patch" } else { $inputBump.Trim().ToLowerInvariant() }
}

if ([string]::IsNullOrWhiteSpace($Summary)) {
    $Summary = Read-Host "Short changelog summary"
    if ([string]::IsNullOrWhiteSpace($Summary)) {
        throw "Summary cannot be empty."
    }
}

$scriptPath = Join-Path $PSScriptRoot "versioning.py"
$created = python $scriptPath create --bump $Bump --summary $Summary
Write-Host "Created changeset: $created"
