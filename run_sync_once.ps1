# PowerShell script to run sync service once
# This will execute a single sync cycle

Write-Host "Starting BadgeRequest_Contractor sync..."

cd GateKeeperAgent\GateKeeperAgent
dotnet run --no-build

Write-Host "Sync complete!"

