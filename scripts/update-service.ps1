# Update GateKeeper Sync Service with new DLL
# Run this script as Administrator

Write-Host "=== Updating GateKeeper Sync Service ===" -ForegroundColor Cyan

# Check if running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run as Administrator!" -ForegroundColor Red
    Write-Host "Right-click PowerShell and select 'Run as Administrator'" -ForegroundColor Yellow
    exit 1
}

$ServiceName = "GateKeeperSyncService"
$ServicePath = "C:\Services\GateKeeperSync"
$SourceDll = "C:\DevSolutions\GateKeeperAgent\GateKeeperAgent\bin\Release\net8.0\GateKeeperAgent.dll"

# Check if service exists
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $service) {
    Write-Host "ERROR: Service '$ServiceName' not found!" -ForegroundColor Red
    exit 1
}

# Check if source DLL exists
if (-not (Test-Path $SourceDll)) {
    Write-Host "ERROR: Source DLL not found: $SourceDll" -ForegroundColor Red
    Write-Host "Please build the project first: cd GateKeeperAgent\GateKeeperAgent; dotnet build --configuration Release" -ForegroundColor Yellow
    exit 1
}

# Check if service directory exists
if (-not (Test-Path $ServicePath)) {
    Write-Host "ERROR: Service directory not found: $ServicePath" -ForegroundColor Red
    Write-Host "Please check the service installation path." -ForegroundColor Yellow
    exit 1
}

$TargetDll = Join-Path $ServicePath "GateKeeperAgent.dll"

Write-Host "`n[1/3] Stopping service..." -ForegroundColor Yellow
Stop-Service -Name $ServiceName -Force
Start-Sleep -Seconds 2

Write-Host "[2/3] Copying new DLL..." -ForegroundColor Yellow
Copy-Item -Path $SourceDll -Destination $TargetDll -Force
Write-Host "  Source: $SourceDll" -ForegroundColor Gray
Write-Host "  Target: $TargetDll" -ForegroundColor Gray

Write-Host "[3/3] Starting service..." -ForegroundColor Yellow
Start-Service -Name $ServiceName
Start-Sleep -Seconds 2

$serviceStatus = Get-Service -Name $ServiceName
if ($serviceStatus.Status -eq "Running") {
    Write-Host "`n[OK] Service updated and started successfully!" -ForegroundColor Green
    Write-Host "  Service Status: $($serviceStatus.Status)" -ForegroundColor Gray
} else {
    Write-Host "`n[WARNING] Service updated but status is: $($serviceStatus.Status)" -ForegroundColor Yellow
    Write-Host "  Check Event Viewer for errors." -ForegroundColor Yellow
}

Write-Host "`nDone!" -ForegroundColor Cyan

