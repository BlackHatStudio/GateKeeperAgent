# PowerShell script to run full sync process
# This will execute sync and verify results

Write-Host "=== Starting Full BadgeRequest_Contractor Sync ===" -ForegroundColor Green

# Build the project
Write-Host "Building project..." -ForegroundColor Yellow
cd GateKeeperAgent\GateKeeperAgent
dotnet build --no-incremental

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!" -ForegroundColor Red
    exit 1
}

# Run sync service (one cycle)
Write-Host "Running sync service..." -ForegroundColor Yellow
dotnet run --no-build

Write-Host "=== Sync Complete ===" -ForegroundColor Green




