# PowerShell script to manually trigger sync
# Usage: .\scripts\manual-sync.ps1 [option]
# Options: approvers, lookup, all (default: all)

param(
    [Parameter(Position=0)]
    [ValidateSet("approvers", "lookup", "all")]
    [string]$Option = "all"
)

$ErrorActionPreference = "Stop"

Write-Host "=== GateKeeper Manual Sync Tool ===" -ForegroundColor Cyan
Write-Host ""

# Get the service directory
$serviceDir = "C:\Services\GateKeeperSync"
$exePath = Join-Path $serviceDir "GateKeeperAgent.exe"

if (-not (Test-Path $exePath)) {
    Write-Host "ERROR: GateKeeperAgent.exe not found at $exePath" -ForegroundColor Red
    Write-Host "Please ensure the service has been published to $serviceDir" -ForegroundColor Yellow
    exit 1
}

Write-Host "Found executable: $exePath" -ForegroundColor Green
Write-Host "Selected option: $Option" -ForegroundColor Yellow
Write-Host ""

# Map PowerShell option to console input
$choice = switch ($Option) {
    "approvers" { "1" }
    "lookup" { "2" }
    "all" { "3" }
}

Write-Host "Starting manual sync..." -ForegroundColor Cyan
Write-Host ""

# Run the manual sync tool
# Note: The console app will prompt for input, so we pipe the choice
$choice | & $exePath manual-sync

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "✅ Manual sync completed successfully!" -ForegroundColor Green
} else {
    Write-Host ""
    Write-Host "❌ Manual sync failed with exit code $LASTEXITCODE" -ForegroundColor Red
    exit $LASTEXITCODE
}

