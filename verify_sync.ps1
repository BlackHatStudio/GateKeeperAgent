# PowerShell script to verify sync status using MCP queries
Write-Host "=== BadgeRequest_Contractor Sync Verification ===" -ForegroundColor Green

Write-Host "`nChecking SQL Server..." -ForegroundColor Yellow
Write-Host "Run: SELECT COUNT(*) FROM gk.BadgeRequest_Contractor WHERE RequestID BETWEEN 1 AND 59;"
Write-Host "Expected: Should match PostgreSQL count"

Write-Host "`nChecking PostgreSQL..." -ForegroundColor Yellow  
Write-Host "Run: SELECT COUNT(*) FROM public.BadgeRequest_Contractor WHERE RequestID <= 59;"
Write-Host "Expected: 59 records (or matching SQL Server count)"

Write-Host "`nBoth databases should have:" -ForegroundColor Cyan
Write-Host "  - Same total record count"
Write-Host "  - All records with proper ID mappings (portal_id/internal_id)"
Write-Host "  - Sync flags properly set"




