# Simple PowerShell script to restart the service (triggers immediate sync)
# Usage: .\scripts\manual-sync-simple.ps1

$ErrorActionPreference = "Stop"

Write-Host "=== GateKeeper Service Restart (Triggers Sync) ===" -ForegroundColor Cyan
Write-Host ""

$serviceName = "GateKeeperSyncService"

# Check if running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "WARNING: Not running as Administrator. Service restart requires admin privileges." -ForegroundColor Yellow
    Write-Host "Please run PowerShell as Administrator and try again." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Alternative: Use the manual-sync.ps1 script which doesn't require admin privileges." -ForegroundColor Cyan
    exit 1
}

try {
    Write-Host "Stopping service: $serviceName..." -ForegroundColor Yellow
    Stop-Service -Name $serviceName -Force -ErrorAction Stop
    Start-Sleep -Seconds 3
    
    Write-Host "Starting service: $serviceName..." -ForegroundColor Yellow
    Start-Service -Name $serviceName -ErrorAction Stop
    
    Write-Host ""
    Write-Host "✅ Service restarted successfully!" -ForegroundColor Green
    Write-Host "The sync cycle will start immediately." -ForegroundColor Cyan
    Write-Host ""
    Write-Host "To monitor sync progress, check:" -ForegroundColor Yellow
    Write-Host "  - Event Viewer: Windows Logs > Application (Source: GateKeeperAgent)" -ForegroundColor Gray
    Write-Host "  - Debug logs: c:\DevSolutions\.cursor\debug.log" -ForegroundColor Gray
    
} catch {
    Write-Host ""
    Write-Host "❌ ERROR: Failed to restart service" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}

