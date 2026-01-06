# PowerShell script to run the company_id migration
# This migrates company.companyid -> company_id and contractor.companyid -> company_id
# to match the CSV specification: FIELD_MAPPING_EXCEL V2.csv

param(
    [string]$ConnectionString = ""
)

Write-Host "Company ID Column Migration Script" -ForegroundColor Cyan
Write-Host "====================================" -ForegroundColor Cyan
Write-Host ""

if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    Write-Host "Error: Connection string is required." -ForegroundColor Red
    Write-Host ""
    Write-Host "Usage:" -ForegroundColor Yellow
    Write-Host "  .\run_company_id_migration.ps1 -ConnectionString 'Host=...;Port=5432;Database=...;Username=...;Password=...;SSL Mode=Require'" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Or set the POSTGRES_CONNECTION_STRING environment variable." -ForegroundColor Yellow
    exit 1
}

$migrationScript = Join-Path $PSScriptRoot "..\sql\migrate_company_id_column.sql"

if (-not (Test-Path $migrationScript)) {
    Write-Host "Error: Migration script not found at: $migrationScript" -ForegroundColor Red
    exit 1
}

Write-Host "Migration script found: $migrationScript" -ForegroundColor Green
Write-Host ""
Write-Host "WARNING: This will rename columns in the database:" -ForegroundColor Yellow
Write-Host "  - company.companyid -> company.company_id" -ForegroundColor Yellow
Write-Host "  - contractor.companyid -> contractor.company_id" -ForegroundColor Yellow
Write-Host ""
$confirm = Read-Host "Do you want to continue? (yes/no)"

if ($confirm -ne "yes") {
    Write-Host "Migration cancelled." -ForegroundColor Yellow
    exit 0
}

Write-Host ""
Write-Host "Reading migration script..." -ForegroundColor Cyan
$sql = Get-Content $migrationScript -Raw

Write-Host "Executing migration..." -ForegroundColor Cyan

try {
    # Use psql if available, otherwise provide instructions
    $psqlPath = Get-Command psql -ErrorAction SilentlyContinue
    
    if ($psqlPath) {
        Write-Host "Using psql command-line tool..." -ForegroundColor Green
        $env:PGPASSWORD = ($ConnectionString -split "Password=")[1] -split ";")[0]
        $host = ($ConnectionString -split "Host=")[1] -split ";")[0]
        $port = ($ConnectionString -split "Port=")[1] -split ";")[0]
        $database = ($ConnectionString -split "Database=")[1] -split ";")[0]
        $username = ($ConnectionString -split "User Id=")[1] -split ";")[0]
        
        if ([string]::IsNullOrWhiteSpace($username)) {
            $username = ($ConnectionString -split "Username=")[1] -split ";")[0]
        }
        
        $sql | & psql -h $host -p $port -U $username -d $database
        
        if ($LASTEXITCODE -eq 0) {
            Write-Host ""
            Write-Host "Migration completed successfully!" -ForegroundColor Green
        } else {
            Write-Host ""
            Write-Host "Migration failed. Check the error messages above." -ForegroundColor Red
            exit 1
        }
    } else {
        Write-Host ""
        Write-Host "psql command-line tool not found." -ForegroundColor Yellow
        Write-Host ""
        Write-Host "Please run the migration script manually using one of these methods:" -ForegroundColor Yellow
        Write-Host ""
        Write-Host "Method 1: Using psql command-line tool" -ForegroundColor Cyan
        Write-Host "  psql -h <host> -p <port> -U <username> -d <database> -f $migrationScript" -ForegroundColor White
        Write-Host ""
        Write-Host "Method 2: Using pgAdmin or another PostgreSQL client" -ForegroundColor Cyan
        Write-Host "  Open the file: $migrationScript" -ForegroundColor White
        Write-Host "  Copy and paste the contents into your PostgreSQL client" -ForegroundColor White
        Write-Host "  Execute the script" -ForegroundColor White
        Write-Host ""
        Write-Host "Method 3: Using .NET/Npgsql" -ForegroundColor Cyan
        Write-Host "  You can create a simple C# console app to execute the SQL script" -ForegroundColor White
        Write-Host ""
        exit 1
    }
} catch {
    Write-Host ""
    Write-Host "Error executing migration: $_" -ForegroundColor Red
    exit 1
} finally {
    if ($env:PGPASSWORD) {
        Remove-Item Env:\PGPASSWORD
    }
}
