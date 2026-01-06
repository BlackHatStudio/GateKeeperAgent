# Create Deployment Package for Client Installation
# This script packages the service for deployment to client environments

param(
    [string]$OutputPath = "C:\Deployment\GateKeeperSync",
    [string]$ProjectPath = "GateKeeperAgent\GateKeeperAgent"
)

Write-Host "=== Creating GateKeeper Sync Service Deployment Package ===" -ForegroundColor Cyan

# Check if project exists
if (-not (Test-Path $ProjectPath)) {
    Write-Host "ERROR: Project path not found: $ProjectPath" -ForegroundColor Red
    Write-Host "Please run this script from the GateKeeperAgent directory" -ForegroundColor Yellow
    exit 1
}

# Create output directory
if (Test-Path $OutputPath) {
    Write-Host "`n[1/5] Cleaning existing output directory..." -ForegroundColor Yellow
    Remove-Item -Path $OutputPath -Recurse -Force
}
New-Item -Path $OutputPath -ItemType Directory -Force | Out-Null
Write-Host "[OK] Output directory created: $OutputPath" -ForegroundColor Green

# Build and publish
Write-Host "`n[2/5] Building and publishing application..." -ForegroundColor Yellow
Push-Location $ProjectPath
try {
    dotnet publish --configuration Release --output $OutputPath
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: Build failed!" -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK] Application published" -ForegroundColor Green
}
finally {
    Pop-Location
}

# Copy deployment files
Write-Host "`n[3/5] Copying deployment files..." -ForegroundColor Yellow

# Copy installation script
$installScript = "install-service.ps1"
if (Test-Path $installScript) {
    Copy-Item -Path $installScript -Destination $OutputPath -Force
    Write-Host "[OK] Copied $installScript" -ForegroundColor Green
}

# Copy troubleshooting script
$troubleshootScript = "troubleshoot-service.ps1"
if (Test-Path $troubleshootScript) {
    Copy-Item -Path $troubleshootScript -Destination $OutputPath -Force
    Write-Host "[OK] Copied $troubleshootScript" -ForegroundColor Green
}

# Copy deployment guide
$deploymentGuide = "DEPLOYMENT_GUIDE.md"
if (Test-Path $deploymentGuide) {
    Copy-Item -Path $deploymentGuide -Destination $OutputPath -Force
    Write-Host "[OK] Copied $deploymentGuide" -ForegroundColor Green
}

# Create README
Write-Host "`n[4/5] Creating README..." -ForegroundColor Yellow
$readmeContent = @"
GateKeeper Sync Service - Deployment Package
============================================

This package contains everything needed to install and run the GateKeeper Sync Service
on a Windows Server.

QUICK START:
============

1. Install .NET 8.0 Runtime (if not already installed)
   Download: https://dotnet.microsoft.com/download/dotnet/8.0

2. Edit appsettings.json with your database connection strings

3. Run install-service.ps1 as Administrator

4. Verify service is running:
   Get-Service -Name "GateKeeperSyncService"

For detailed instructions, see DEPLOYMENT_GUIDE.md

FILES INCLUDED:
===============
- GateKeeperAgent.exe (main executable)
- appsettings.json (configuration - EDIT BEFORE INSTALLING)
- install-service.ps1 (installation script)
- troubleshoot-service.ps1 (troubleshooting script)
- DEPLOYMENT_GUIDE.md (complete deployment guide)
- All required DLLs and dependencies

IMPORTANT:
==========
- Edit appsettings.json with correct connection strings BEFORE installation
- Run install-service.ps1 as Administrator
- Service will sync every 5 minutes by default (configurable in appsettings.json)

SUPPORT:
========
See DEPLOYMENT_GUIDE.md for troubleshooting and support information.
"@

$readmePath = Join-Path $OutputPath "README.txt"
Set-Content -Path $readmePath -Value $readmeContent -Encoding UTF8
Write-Host "[OK] README.txt created" -ForegroundColor Green

# Create appsettings template reminder
Write-Host "`n[5/5] Creating configuration reminder..." -ForegroundColor Yellow
$configReminder = @"
⚠️  IMPORTANT: CONFIGURE BEFORE INSTALLATION ⚠️

Edit appsettings.json and update:
1. SqlServer:ConnectionString
2. Postgres:ConnectionString

Then run: .\install-service.ps1 (as Administrator)
"@

$reminderPath = Join-Path $OutputPath "CONFIGURE-FIRST.txt"
Set-Content -Path $reminderPath -Value $configReminder -Encoding UTF8
Write-Host "[OK] Configuration reminder created" -ForegroundColor Green

# Summary
Write-Host "`n=== Deployment Package Created ===" -ForegroundColor Cyan
Write-Host "Location: $OutputPath" -ForegroundColor White
Write-Host "`nNext Steps:" -ForegroundColor Yellow
Write-Host "1. Edit $OutputPath\appsettings.json with connection strings" -ForegroundColor Gray
Write-Host "2. Transfer package to client server" -ForegroundColor Gray
Write-Host "3. Run install-service.ps1 as Administrator" -ForegroundColor Gray
Write-Host "`nPackage Size:" -ForegroundColor Yellow
$packageSize = (Get-ChildItem -Path $OutputPath -Recurse | Measure-Object -Property Length -Sum).Sum / 1MB
Write-Host "  $([Math]::Round($packageSize, 2)) MB" -ForegroundColor Gray

Write-Host "`n✅ Deployment package ready!" -ForegroundColor Green

