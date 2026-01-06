# BadgeRequest RequestID Migration Summary

## Overview

This document summarizes the work completed to make Postgres `RequestID` the single source of truth for BadgeRequest records, eliminating the need for crosswalk columns (`portal_request_id` and `internal_request_id`).

## Completed Work

### 1. Database Structure Investigation ✅

**SQL Server (`gk.BadgeRequest`):**
- `RequestID` is currently IDENTITY (seed=1, increment=1)
- Primary key constraint: `PK__BadgeReq__33A8519ACCCA77D7`
- Foreign key from `BadgeRequest_Contractor.RequestID` (CASCADE delete)
- All 59 records have `portal_request_id` set

**Postgres (`public.BadgeRequest`):**
- `RequestID` uses sequence: `BadgeRequest_RequestID_seq` (last value: 60)
- Primary key constraint: `BadgeRequest_pkey`
- Foreign key from `BadgeRequest_Contractor.RequestID` (CASCADE delete)
- 59 records have `internal_request_id` set, 1 record is portal-created (NULL)

**Dependent Tables:**
- `BadgeRequest_Contractor` (both databases)
- `BadgeRequest_Gate` (both databases)
- `BadgeRequest_History` (both databases)

### 2. Migration Scripts Created ✅

**`sql/migrate-badgerequest-requestid.sql`:**
- Updates SQL Server `RequestID` values to match Postgres `RequestID` via `portal_request_id` mapping
- Handles conflicts by temporarily using negative IDs
- Updates dependent tables (`BadgeRequest_Contractor`, `BadgeRequest_Gate`, `BadgeRequest_History`)
- Creates backup table for rollback
- Includes verification steps

**`sql/remove-identity-from-badgerequest-requestid.sql`:**
- Removes IDENTITY property from SQL Server `RequestID` column
- Uses safe approach: creates new column, copies data, drops old column, renames
- Recreates all constraints and foreign keys
- Includes verification steps

### 3. Sync Engine Updates ✅

**`src/sync/syncPlan.ts`:**
- Updated BadgeRequest mapping to use `RequestID: "RequestID"` (direct mapping)
- Removed `portal_request_id` and `internal_request_id` from column map
- Added comment noting these columns are deprecated

**`src/sync/syncEngine.ts`:**
- Removed all BadgeRequest-specific crosswalk logic
- SQL→PG: Now uses `RequestID` directly as conflict key (not `internal_request_id`)
- PG→SQL: Now uses `RequestID` directly (not `portal_request_id` crosswalk)
- Removed special handling for portal-created rows
- Insert new records with Postgres `RequestID` value directly into SQL Server
- Code compiles successfully ✅

## Next Steps (User Action Required)

### Step 1: Test Migration Scripts

1. **Backup databases:**
   ```sql
   -- SQL Server
   BACKUP DATABASE [GateKeeperV2] TO DISK = 'C:\Backups\GateKeeperV2_PreMigration.bak';
   
   -- Postgres (use pg_dump or Supabase backup)
   ```

2. **Test on non-production environment:**
   - Run `migrate-badgerequest-requestid.sql` first
   - Verify RequestID values match Postgres values
   - Run `remove-identity-from-badgerequest-requestid.sql`
   - Verify RequestID is no longer IDENTITY
   - Test sync in both directions

### Step 2: Execute Migration (Production)

1. **Schedule maintenance window**
2. **Run migration scripts in order:**
   ```sql
   -- Step 1: Update RequestID values
   -- Execute: sql/migrate-badgerequest-requestid.sql
   
   -- Step 2: Remove IDENTITY
   -- Execute: sql/remove-identity-from-badgerequest-requestid.sql
   ```

3. **Verify migration:**
   ```sql
   -- Check RequestID values match
   SELECT br.RequestID, br.portal_request_id
   FROM gk.BadgeRequest br
   WHERE br.RequestID != br.portal_request_id;
   -- Should return 0 rows
   
   -- Check RequestID is not IDENTITY
   SELECT is_identity
   FROM sys.columns c
   INNER JOIN sys.tables t ON c.object_id = t.object_id
   INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
   WHERE s.name = 'gk' AND t.name = 'BadgeRequest' AND c.name = 'RequestID';
   -- Should return 0 (false)
   ```

### Step 3: Deploy Updated Sync Engine

1. **Build and deploy:**
   ```bash
   cd GateKeeperAgent
   npm run build
   # Deploy dist/ folder to server
   ```

2. **Restart GateKeeperAgent service:**
   ```powershell
   Restart-Service GateKeeperSyncService
   ```

### Step 4: Verify Sync

1. **Run diagnostic script:**
   ```bash
   node scripts/diagnose-badge-request-sync.js
   ```

2. **Test sync in both directions:**
   - Create new record in Postgres → verify syncs to SQL Server with same `RequestID`
   - Update record in SQL Server → verify updates Postgres record
   - Update record in Postgres → verify updates SQL Server record

3. **Verify dependent tables:**
   - Check `BadgeRequest_Contractor` syncs correctly
   - Check `BadgeRequest_Gate` syncs correctly
   - Check `BadgeRequest_History` syncs correctly

## Rollback Plan

If issues occur:

1. **Restore from backup:**
   ```sql
   -- SQL Server
   RESTORE DATABASE [GateKeeperV2] FROM DISK = 'C:\Backups\GateKeeperV2_PreMigration.bak';
   ```

2. **Restore sync engine code:**
   - Revert to previous version with crosswalk logic
   - Rebuild and redeploy

3. **Restore sync plan:**
   - Revert `syncPlan.ts` to use crosswalk columns

## Files Modified

1. `GateKeeperAgent/sql/migrate-badgerequest-requestid.sql` (NEW)
2. `GateKeeperAgent/sql/remove-identity-from-badgerequest-requestid.sql` (NEW)
3. `GateKeeperAgent/src/sync/syncPlan.ts` (MODIFIED)
4. `GateKeeperAgent/src/sync/syncEngine.ts` (MODIFIED)

## Files Created (Diagnostic)

1. `GateKeeperAgent/scripts/investigate-sql-badgerequest-structure.js`
2. `GateKeeperAgent/scripts/investigate-pg-badgerequest-structure.js`
3. `GateKeeperAgent/scripts/identify-dependent-tables.js`

## Expected Outcome

After migration:
- ✅ Postgres `RequestID` is the single source of truth
- ✅ SQL Server `RequestID` directly matches Postgres `RequestID`
- ✅ Sync uses `RequestID` directly without crosswalk columns
- ✅ Simpler, more maintainable sync architecture
- ✅ Reduced risk of sync mismatches

## Notes

- Crosswalk columns (`portal_request_id`, `internal_request_id`) are deprecated but not removed
- They can be dropped in a future cleanup phase after verifying sync works correctly
- The sync engine no longer reads or writes these columns

