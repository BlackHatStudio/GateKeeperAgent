# GateKeeper Sync Service - Client Deployment Guide

## 📋 Overview

This guide provides step-by-step instructions for deploying the GateKeeper Sync Service to a client's Windows Server environment.

---

## ✅ Prerequisites

### Server Requirements
- **OS:** Windows Server 2016 or later (or Windows 10/11 for testing)
- **.NET Runtime:** .NET 8.0 Runtime (not SDK)
- **Permissions:** Administrator access for installation
- **Network:** Access to both SQL Server and PostgreSQL databases

### Software to Install
1. **.NET 8.0 Runtime** (if not already installed)
   - Download: https://dotnet.microsoft.com/download/dotnet/8.0
   - Install: `dotnet-runtime-8.0.x-win-x64.exe`
   - Verify: `dotnet --list-runtimes` (should show `Microsoft.NETCore.App 8.0.x`)

---

## 📦 Deployment Package Contents

Create a deployment package with the following structure:

```
GateKeeperSync-Deployment/
├── GateKeeperAgent.exe
├── GateKeeperAgent.dll
├── GateKeeperAgent.pdb (optional, for debugging)
├── GateKeeperAgent.runtimeconfig.json
├── GateKeeperAgent.deps.json
├── appsettings.json (template)
├── appsettings.Production.json (optional)
├── All required DLLs (from publish output)
├── install-service.ps1
├── DEPLOYMENT_GUIDE.md (this file)
└── README.txt
```

---

## 🚀 Deployment Steps

### Step 1: Prepare Deployment Package

#### Option A: Build from Source (Recommended)
```powershell
# On development machine
cd C:\DevSolutions\GateKeeperAgent\GateKeeperAgent
dotnet publish --configuration Release --output "C:\Deployment\GateKeeperSync"
```

#### Option B: Copy from Existing Installation
```powershell
# Copy from C:\Services\GateKeeperSync
Copy-Item -Path "C:\Services\GateKeeperSync\*" -Destination "C:\Deployment\GateKeeperSync" -Recurse
```

### Step 2: Configure appsettings.json

**IMPORTANT:** Update connection strings before deployment!

Edit `appsettings.json`:

```json
{
  "SqlServer": {
    "ConnectionString": "Server=YOUR_SQL_SERVER;Database=GateKeeperV2;User Id=YOUR_USER;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
  },
  "Postgres": {
    "ConnectionString": "Host=YOUR_POSTGRES_HOST;Port=5432;Database=postgres;Username=YOUR_USER;Password=YOUR_PASSWORD;SslMode=Require"
  },
  "Sync": {
    "Loop": true,
    "IntervalSeconds": 300
  }
}
```

**Security Note:** Consider using:
- Windows Authentication for SQL Server
- Environment variables for sensitive data
- Azure Key Vault or similar for production

### Step 3: Transfer to Client Server

1. **Copy deployment package** to client server (e.g., `C:\Deployment\GateKeeperSync`)
2. **Verify all files** are present
3. **Test executable** manually first:
   ```powershell
   cd C:\Deployment\GateKeeperSync
   .\GateKeeperAgent.exe
   ```
   - Should start and begin syncing
   - Press Ctrl+C to stop
   - If errors occur, fix before proceeding

### Step 4: Install as Windows Service

#### Option A: Using Installation Script (Recommended)

1. **Open PowerShell as Administrator**
2. **Navigate to deployment folder:**
   ```powershell
   cd C:\Deployment\GateKeeperSync
   ```
3. **Update install-service.ps1** with correct paths:
   ```powershell
   $PublishPath = "C:\Services\GateKeeperSync"  # Change if needed
   ```
4. **Run installation:**
   ```powershell
   .\install-service.ps1
   ```

#### Option B: Manual Installation

```powershell
# As Administrator
$ServiceName = "GateKeeperSyncService"
$ServiceDisplayName = "GateKeeper Sync Service"
$ServiceDescription = "Syncs BadgeRequest and BadgeRequest_Contractor between PostgreSQL and SQL Server"
$InstallPath = "C:\Services\GateKeeperSync"
$exePath = Join-Path $InstallPath "GateKeeperAgent.exe"

# Create service
sc.exe create $ServiceName binPath= "$exePath" start= auto DisplayName= "$ServiceDisplayName"
sc.exe description $ServiceName "$ServiceDescription"

# Start service
Start-Service -Name $ServiceName
```

### Step 5: Verify Installation

```powershell
# Check service status
Get-Service -Name "GateKeeperSyncService"

# Should show: Status: Running

# Check recent logs
Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 10

# Or view in Event Viewer
eventvwr.msc
# Navigate to: Windows Logs → Application
# Filter by Source: GateKeeperSyncService
```

---

## ⚙️ Configuration Options

### Sync Interval

Edit `C:\Services\GateKeeperSync\appsettings.json`:

```json
{
  "Sync": {
    "Loop": true,
    "IntervalSeconds": 300    // 5 minutes (300 seconds)
  }
}
```

**Common intervals:**
- **1 minute:** `60` (high frequency)
- **5 minutes:** `300` (default, recommended)
- **10 minutes:** `600`
- **30 minutes:** `1800` (low frequency)

**After changes, restart service:**
```powershell
Restart-Service -Name "GateKeeperSyncService"
```

### Connection Strings

#### SQL Server Options

**SQL Authentication:**
```
Server=server,port;Database=GateKeeperV2;User Id=username;Password=password;Encrypt=True;TrustServerCertificate=True;
```

**Windows Authentication:**
```
Server=server,port;Database=GateKeeperV2;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;
```

#### PostgreSQL Options

**Standard:**
```
Host=hostname;Port=5432;Database=database;Username=username;Password=password;SslMode=Require
```

**Connection Pooling (Supabase):**
```
Host=hostname.pooler.supabase.com;Port=5432;Database=postgres;Username=user;Password=pass;SslMode=Require
```

---

## 🔍 Monitoring & Maintenance

### View Service Status

```powershell
# Quick status
Get-Service -Name "GateKeeperSyncService"

# Detailed status
Get-Service -Name "GateKeeperSyncService" | Format-List *
```

### View Logs

**PowerShell:**
```powershell
# Recent logs
Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 50

# Errors only
Get-EventLog -LogName Application -Source "GateKeeperSyncService" -EntryType Error -Newest 20
```

**Event Viewer:**
1. Open `eventvwr.msc`
2. Navigate to: **Windows Logs** → **Application**
3. Filter by Source: `GateKeeperSyncService`

### Service Management

```powershell
# Start
Start-Service -Name "GateKeeperSyncService"

# Stop
Stop-Service -Name "GateKeeperSyncService"

# Restart
Restart-Service -Name "GateKeeperSyncService"

# Check status
Get-Service -Name "GateKeeperSyncService"
```

---

## 🔧 Troubleshooting

### Service Won't Start

1. **Check Event Log:**
   ```powershell
   Get-EventLog -LogName Application -Newest 20 | Where-Object { $_.Message -like '*GateKeeper*' }
   ```

2. **Verify executable:**
   ```powershell
   cd C:\Services\GateKeeperSync
   .\GateKeeperAgent.exe
   ```
   - If it runs manually, the issue is service configuration
   - If it fails, check connection strings and dependencies

3. **Verify appsettings.json exists:**
   ```powershell
   Test-Path "C:\Services\GateKeeperSync\appsettings.json"
   ```

4. **Check .NET Runtime:**
   ```powershell
   dotnet --list-runtimes
   ```
   - Should show `Microsoft.NETCore.App 8.0.x`

### Service Stops Unexpectedly

1. **Check logs** for errors
2. **Verify database connectivity:**
   - SQL Server accessible?
   - PostgreSQL accessible?
   - Firewall rules correct?
3. **Check system resources:**
   - Memory available?
   - Disk space?

### Service Not Syncing

1. **Verify Loop is enabled:**
   ```powershell
   Get-Content "C:\Services\GateKeeperSync\appsettings.json" | Select-String "Loop"
   ```
   - Should show: `"Loop": true`

2. **Check database sync flags:**
   ```sql
   -- SQL Server
   SELECT COUNT(*) FROM gk.BadgeRequest WHERE synced_to_portal = 0;
   SELECT COUNT(*) FROM gk.BadgeRequest_Contractor WHERE synced_to_portal = 0;
   ```

3. **Check service is running:**
   ```powershell
   Get-Service -Name "GateKeeperSyncService"
   ```

---

## 📝 Deployment Checklist

- [ ] .NET 8.0 Runtime installed
- [ ] Deployment package prepared
- [ ] `appsettings.json` configured with correct connection strings
- [ ] Executable tested manually
- [ ] Service installed
- [ ] Service started and running
- [ ] Logs verified (no errors)
- [ ] Sync tested (check database flags)
- [ ] Service set to auto-start on boot
- [ ] Monitoring configured (if needed)

---

## 🔄 Updates & Upgrades

### Updating the Service

1. **Stop service:**
   ```powershell
   Stop-Service -Name "GateKeeperSyncService"
   ```

2. **Backup current installation:**
   ```powershell
   Copy-Item -Path "C:\Services\GateKeeperSync" -Destination "C:\Services\GateKeeperSync-Backup" -Recurse
   ```

3. **Copy new files:**
   ```powershell
   Copy-Item -Path "C:\Deployment\GateKeeperSync\*" -Destination "C:\Services\GateKeeperSync" -Recurse -Force
   ```

4. **Update appsettings.json** if needed (preserve connection strings)

5. **Start service:**
   ```powershell
   Start-Service -Name "GateKeeperSyncService"
   ```

6. **Verify:**
   ```powershell
   Get-Service -Name "GateKeeperSyncService"
   Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 5
   ```

---

## 🗑️ Uninstallation

```powershell
# Stop service
Stop-Service -Name "GateKeeperSyncService" -Force

# Delete service
sc.exe delete "GateKeeperSyncService"

# Remove files (optional)
Remove-Item -Path "C:\Services\GateKeeperSync" -Recurse -Force
```

---

## 📞 Support

### Logs to Collect for Support

1. **Service status:**
   ```powershell
   Get-Service -Name "GateKeeperSyncService" | Format-List *
   ```

2. **Recent logs:**
   ```powershell
   Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 50 | Export-Csv -Path "service-logs.csv"
   ```

3. **Configuration (remove passwords):**
   ```powershell
   Get-Content "C:\Services\GateKeeperSync\appsettings.json"
   ```

4. **System info:**
   ```powershell
   dotnet --list-runtimes
   Get-WmiObject Win32_OperatingSystem | Select-Object Caption, Version
   ```

---

## ✅ Post-Deployment Verification

Run these checks to ensure successful deployment:

```powershell
# 1. Service is running
Get-Service -Name "GateKeeperSyncService" | Select-Object Status
# Expected: Running

# 2. No recent errors
Get-EventLog -LogName Application -Source "GateKeeperSyncService" -EntryType Error -Newest 5
# Expected: No errors (or explainable errors)

# 3. Sync is working (check database)
# SQL Server: Check synced_to_portal flags
# PostgreSQL: Check synced_to_secure flags

# 4. Service auto-starts
Get-Service -Name "GateKeeperSyncService" | Select-Object StartType
# Expected: Automatic
```

---

**Deployment Complete!** 🎉

The service is now running and will sync every 5 minutes (or your configured interval).

