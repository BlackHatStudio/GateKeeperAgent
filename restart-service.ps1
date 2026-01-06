# Quick script to rebuild and restart the service
# Run as Administrator

Write-Host "=== Rebuilding and Restarting GateKeeper Sync Service ===" -ForegroundColor Cyan

$ServiceName = "GateKeeperSyncService"
$PublishPath = "C:\Services\GateKeeperSync"
$ProjectPath = "GateKeeperAgent\GateKeeperAgent"

# Stop service
Write-Host "`n[1/4] Stopping service..." -ForegroundColor Yellow
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service -and $service.Status -eq 'Running') {
    Stop-Service -Name $ServiceName -Force
    Start-Sleep -Seconds 3
    Write-Host "[OK] Service stopped" -ForegroundColor Green
} else {
    Write-Host "Service is not running" -ForegroundColor Gray
}

# Rebuild
Write-Host "`n[2/4] Rebuilding application..." -ForegroundColor Yellow
Push-Location $ProjectPath
try {
    dotnet publish --configuration Release --output $PublishPath
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: Build failed!" -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK] Application rebuilt" -ForegroundColor Green
}
finally {
    Pop-Location
}

# Start service
Write-Host "`n[3/4] Starting service..." -ForegroundColor Yellow
Start-Service -Name $ServiceName
Start-Sleep -Seconds 3

# Verify
Write-Host "`n[4/4] Verifying service status..." -ForegroundColor Yellow
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service -and $service.Status -eq 'Running') {
    Write-Host "[OK] Service is running!" -ForegroundColor Green
} else {
    Write-Host "WARNING: Service may not have started. Status: $($service.Status)" -ForegroundColor Yellow
    Write-Host "Check logs: Get-EventLog -LogName Application -Newest 10" -ForegroundColor Yellow
}

Write-Host "`n=== Complete ===" -ForegroundColor Cyan

