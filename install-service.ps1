# GateKeeper Sync Service Installation Script
# Run this script as Administrator

Write-Host "=== GateKeeper Sync Service Installation ===" -ForegroundColor Cyan

# Check if running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run as Administrator!" -ForegroundColor Red
    Write-Host "Right-click PowerShell and select 'Run as Administrator'" -ForegroundColor Yellow
    exit 1
}

# Configuration
$ServiceName = "GateKeeperSyncService"
$ServiceDisplayName = "GateKeeper Sync Service"
$ServiceDescription = "Syncs BadgeRequest and BadgeRequest_Contractor between PostgreSQL and SQL Server"
$PublishPath = "C:\Services\GateKeeperSync"
# Get the script directory and find the project path
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectPath = Join-Path $scriptDir "GateKeeperAgent"

# Step 1: Build and Publish
Write-Host "`n[1/4] Building and publishing application..." -ForegroundColor Yellow
if (Test-Path $ProjectPath) {
    Push-Location $ProjectPath
    try {
        dotnet publish --configuration Release --output $PublishPath
        if ($LASTEXITCODE -ne 0) {
            Write-Host "ERROR: Build failed!" -ForegroundColor Red
            exit 1
        }
        Write-Host "[OK] Application published to $PublishPath" -ForegroundColor Green
    }
    finally {
        Pop-Location
    }
} else {
    Write-Host "ERROR: Project path not found: $ProjectPath" -ForegroundColor Red
    exit 1
}

# Step 2: Check if service already exists
Write-Host "`n[2/4] Checking for existing service..." -ForegroundColor Yellow
$existingService = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existingService) {
    Write-Host "Service already exists. Stopping and removing..." -ForegroundColor Yellow
    if ($existingService.Status -eq 'Running') {
        Stop-Service -Name $ServiceName -Force
        Start-Sleep -Seconds 2
    }
    sc.exe delete $ServiceName
    Start-Sleep -Seconds 2
}

# Step 3: Install Service
Write-Host "`n[3/4] Installing Windows Service..." -ForegroundColor Yellow
$exePath = Join-Path $PublishPath "GateKeeperAgent.exe"
if (-not (Test-Path $exePath)) {
    Write-Host "ERROR: Executable not found: $exePath" -ForegroundColor Red
    exit 1
}

# Create service - sc.exe requires proper spacing and quoting
& sc.exe create $ServiceName binPath= "$exePath" start= auto DisplayName= "$ServiceDisplayName"
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Failed to create service!" -ForegroundColor Red
    exit 1
}

sc.exe description $ServiceName "$ServiceDescription"
Write-Host "[OK] Service installed: $ServiceName" -ForegroundColor Green

# Step 4: Start Service
Write-Host "`n[4/4] Starting service..." -ForegroundColor Yellow
Start-Service -Name $ServiceName
Start-Sleep -Seconds 3

# Verify
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service -and $service.Status -eq 'Running') {
    Write-Host "[OK] Service started successfully!" -ForegroundColor Green
} else {
    Write-Host "WARNING: Service may not have started. Check status:" -ForegroundColor Yellow
    Write-Host "  Get-Service $ServiceName" -ForegroundColor Yellow
}

# Summary
Write-Host "`n=== Installation Complete ===" -ForegroundColor Cyan
Write-Host "Service Name: $ServiceName" -ForegroundColor White
Write-Host "Display Name: $ServiceDisplayName" -ForegroundColor White
Write-Host "Status: $($service.Status)" -ForegroundColor White
Write-Host "`nService Management Commands:" -ForegroundColor Cyan
Write-Host "  Start:   Start-Service $ServiceName" -ForegroundColor Gray
Write-Host "  Stop:    Stop-Service $ServiceName" -ForegroundColor Gray
Write-Host "  Restart: Restart-Service $ServiceName" -ForegroundColor Gray
Write-Host "  Status:  Get-Service $ServiceName" -ForegroundColor Gray
Write-Host "`nView Logs:" -ForegroundColor Cyan
Write-Host "  Get-EventLog -LogName Application -Source '$ServiceName' -Newest 50" -ForegroundColor Gray

