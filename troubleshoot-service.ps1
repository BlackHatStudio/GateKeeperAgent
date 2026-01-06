# Troubleshooting script for GateKeeper Sync Service
# Run as Administrator

Write-Host "=== GateKeeper Sync Service Troubleshooting ===" -ForegroundColor Cyan

$ServiceName = "GateKeeperSyncService"
$PublishPath = "C:\Services\GateKeeperSync"
$exePath = Join-Path $PublishPath "GateKeeperAgent.exe"

# Check 1: Service exists
Write-Host "`n[1] Checking if service exists..." -ForegroundColor Yellow
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service) {
    Write-Host "[OK] Service exists" -ForegroundColor Green
    Write-Host "  Status: $($service.Status)" -ForegroundColor Gray
    Write-Host "  StartType: $($service.StartType)" -ForegroundColor Gray
} else {
    Write-Host "[ERROR] Service does not exist!" -ForegroundColor Red
    exit 1
}

# Check 2: Executable exists
Write-Host "`n[2] Checking if executable exists..." -ForegroundColor Yellow
if (Test-Path $exePath) {
    Write-Host "[OK] Executable found: $exePath" -ForegroundColor Green
    $fileInfo = Get-Item $exePath
    Write-Host "  Size: $($fileInfo.Length) bytes" -ForegroundColor Gray
    Write-Host "  Modified: $($fileInfo.LastWriteTime)" -ForegroundColor Gray
} else {
    Write-Host "[ERROR] Executable not found: $exePath" -ForegroundColor Red
    exit 1
}

# Check 3: appsettings.json exists
Write-Host "`n[3] Checking if appsettings.json exists..." -ForegroundColor Yellow
$configPath = Join-Path $PublishPath "appsettings.json"
if (Test-Path $configPath) {
    Write-Host "[OK] appsettings.json found" -ForegroundColor Green
} else {
    Write-Host "[ERROR] appsettings.json not found!" -ForegroundColor Red
    exit 1
}

# Check 4: Service configuration
Write-Host "`n[4] Checking service configuration..." -ForegroundColor Yellow
$serviceConfig = Get-WmiObject Win32_Service -Filter "Name='$ServiceName'"
if ($serviceConfig) {
    Write-Host "[OK] Service configuration:" -ForegroundColor Green
    Write-Host "  Path: $($serviceConfig.PathName)" -ForegroundColor Gray
    Write-Host "  StartMode: $($serviceConfig.StartMode)" -ForegroundColor Gray
    Write-Host "  State: $($serviceConfig.State)" -ForegroundColor Gray
    Write-Host "  StartName: $($serviceConfig.StartName)" -ForegroundColor Gray
}

# Check 5: Test running executable manually
Write-Host "`n[5] Testing executable manually (5 second test)..." -ForegroundColor Yellow
$job = Start-Job -ScriptBlock {
    param($exePath)
    Set-Location (Split-Path $exePath)
    & $exePath
} -ArgumentList $exePath

Start-Sleep -Seconds 5
Stop-Job $job -ErrorAction SilentlyContinue
Remove-Job $job -ErrorAction SilentlyContinue
Write-Host "[OK] Executable can be started" -ForegroundColor Green

# Check 6: Event Log errors
Write-Host "`n[6] Checking recent Event Log errors..." -ForegroundColor Yellow
$errors = Get-EventLog -LogName Application -Newest 20 | Where-Object {
    ($_.TimeGenerated -gt (Get-Date).AddMinutes(-10)) -and
    ($_.EntryType -eq 'Error' -or $_.EntryType -eq 'Warning') -and
    ($_.Source -like '*GateKeeper*' -or $_.Message -like '*GateKeeper*')
}

if ($errors) {
    Write-Host "[WARNING] Found recent errors:" -ForegroundColor Yellow
    $errors | Select-Object -First 3 | ForEach-Object {
        Write-Host "  [$($_.TimeGenerated)] $($_.EntryType): $($_.Message.Substring(0, [Math]::Min(100, $_.Message.Length)))" -ForegroundColor Gray
    }
} else {
    Write-Host "[OK] No recent errors found" -ForegroundColor Green
}

# Check 7: Try to start service
Write-Host "`n[7] Attempting to start service..." -ForegroundColor Yellow
try {
    Start-Service -Name $ServiceName -ErrorAction Stop
    Start-Sleep -Seconds 3
    $service = Get-Service -Name $ServiceName
    if ($service.Status -eq 'Running') {
        Write-Host "[OK] Service started successfully!" -ForegroundColor Green
    } else {
        Write-Host "[ERROR] Service did not start. Status: $($service.Status)" -ForegroundColor Red
    }
} catch {
    Write-Host "[ERROR] Failed to start service: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "`nTry running this command manually as Administrator:" -ForegroundColor Yellow
    Write-Host "  sc.exe start $ServiceName" -ForegroundColor Gray
}

Write-Host "`n=== Troubleshooting Complete ===" -ForegroundColor Cyan

