# Install GateKeeper Sync Service as Windows Service

## ✅ Configuration Complete

The service has been configured to:
- ✅ Run as a Windows Service
- ✅ Run continuously in a loop (every 5 minutes)

---

## 📋 Prerequisites

1. **Build the application:**
   ```bash
   cd GateKeeperAgent/GateKeeperAgent
   dotnet build --configuration Release
   ```

2. **Publish the application:**
   ```bash
   dotnet publish --configuration Release --output "C:\Services\GateKeeperSync"
   ```

---

## 🔧 Installation Steps

### Step 1: Open PowerShell as Administrator

Right-click PowerShell → "Run as Administrator"

### Step 2: Navigate to Published Folder

```powershell
cd C:\Services\GateKeeperSync
```

### Step 3: Install as Windows Service

```powershell
# Install the service
sc.exe create "GateKeeperSyncService" binPath="C:\Services\GateKeeperSync\GateKeeperAgent.exe" start=auto

# Set service description
sc.exe description "GateKeeperSyncService" "Syncs BadgeRequest and BadgeRequest_Contractor between PostgreSQL and SQL Server"

# Start the service
sc.exe start "GateKeeperSyncService"
```

### Step 4: Verify Service Status

```powershell
# Check service status
sc.exe query "GateKeeperSyncService"

# View service details
Get-Service "GateKeeperSyncService"
```

---

## 🎛️ Service Management

### Start Service
```powershell
sc.exe start "GateKeeperSyncService"
# OR
Start-Service "GateKeeperSyncService"
```

### Stop Service
```powershell
sc.exe stop "GateKeeperSyncService"
# OR
Stop-Service "GateKeeperSyncService"
```

### Restart Service
```powershell
Restart-Service "GateKeeperSyncService"
```

### Uninstall Service
```powershell
sc.exe stop "GateKeeperSyncService"
sc.exe delete "GateKeeperSyncService"
```

---

## 📊 Service Configuration

### Current Settings (appsettings.json)

```json
{
  "Sync": {
    "Loop": true,            // ✅ Enabled - runs continuously
    "IntervalSeconds": 300   // Runs every 5 minutes
  }
}
```

### Adjust Sync Interval

Edit `appsettings.json` in the service folder (`C:\Services\GateKeeperSync\appsettings.json`):

- **1 minute:** `"IntervalSeconds": 60`
- **5 minutes:** `"IntervalSeconds": 300` (current)
- **10 minutes:** `"IntervalSeconds": 600`
- **30 minutes:** `"IntervalSeconds": 1800`

**After changing, restart the service:**
```powershell
Restart-Service "GateKeeperSyncService"
```

---

## 📝 Viewing Logs

### Option 1: Windows Event Viewer
1. Open **Event Viewer** (`eventvwr.msc`)
2. Navigate to: **Windows Logs** → **Application**
3. Filter by source: `GateKeeperAgent` or `GateKeeperSyncService`

### Option 2: Service Output
If logging to file is configured, check the log file location.

### Option 3: Check Service Status
```powershell
Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 50
```

---

## 🔍 Troubleshooting

### Service Won't Start

1. **Check service status:**
   ```powershell
   Get-Service "GateKeeperSyncService"
   ```

2. **Check Windows Event Log:**
   ```powershell
   Get-EventLog -LogName Application -Source "GateKeeperSyncService" -Newest 10
   ```

3. **Verify connection strings** in `appsettings.json`

4. **Check file permissions** - Service account needs read/write access

### Service Stops Unexpectedly

1. **Check logs** for errors
2. **Verify database connectivity**
3. **Check available memory/disk space**
4. **Review sync interval** - may be too frequent

### Service Not Syncing

1. **Verify `Loop: true`** in `appsettings.json`
2. **Check sync flags** in database:
   ```sql
   -- SQL Server
   SELECT COUNT(*) FROM gk.BadgeRequest WHERE synced_to_portal = 0;
   SELECT COUNT(*) FROM gk.BadgeRequest_Contractor WHERE synced_to_portal = 0;
   
   -- PostgreSQL
   SELECT COUNT(*) FROM public."BadgeRequest" WHERE "synced_to_secure" = false;
   SELECT COUNT(*) FROM public."BadgeRequest_Contractor" WHERE "synced_to_portal" = false;
   ```

---

## ✅ Verification

After installation, verify the service is running:

```powershell
# Check service status
Get-Service "GateKeeperSyncService"

# Should show: Status: Running
```

**Expected Behavior:**
- Service starts automatically on system boot
- Runs sync operations every 5 minutes
- Continues running in background
- Logs sync activity to Windows Event Log

---

## 🎯 Quick Install Script

Save this as `install-service.ps1` and run as Administrator:

```powershell
# Build and publish
cd GateKeeperAgent\GateKeeperAgent
dotnet publish --configuration Release --output "C:\Services\GateKeeperSync"

# Install service
sc.exe create "GateKeeperSyncService" binPath="C:\Services\GateKeeperSync\GateKeeperAgent.exe" start=auto
sc.exe description "GateKeeperSyncService" "Syncs BadgeRequest between PostgreSQL and SQL Server"

# Start service
sc.exe start "GateKeeperSyncService"

# Verify
Get-Service "GateKeeperSyncService"
Write-Host "Service installed and started successfully!"
```

---

## 📌 Notes

- **Service Account:** Runs under the account that installed it (usually LocalSystem)
- **Auto-Start:** Configured to start automatically on boot
- **Sync Interval:** Currently 5 minutes (300 seconds)
- **Logging:** Outputs to Windows Event Log

**The service is now configured to run continuously and will sync every 5 minutes!**

