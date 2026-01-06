GateKeeper Sync Service - Quick Deployment Reference
====================================================

DEPLOYMENT PACKAGE CREATION:
----------------------------
Run: .\create-deployment-package.ps1

This creates a complete deployment package in C:\Deployment\GateKeeperSync

CLIENT INSTALLATION:
--------------------
1. Install .NET 8.0 Runtime
2. Edit appsettings.json (connection strings)
3. Run install-service.ps1 as Administrator
4. Verify: Get-Service -Name "GateKeeperSyncService"

DETAILED GUIDE:
---------------
See DEPLOYMENT_GUIDE.md for complete instructions

