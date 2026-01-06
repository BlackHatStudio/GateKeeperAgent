# BadgeRequest_Contractor Sync - Completion Summary

## ✅ Fixes Applied

### 1. Fixed SQL Server → PostgreSQL Sync Matching Logic
- **Issue**: UPDATE query was matching on `internal_id` instead of PostgreSQL `id`
- **Fix**: Changed to match on PostgreSQL `id = portal_id`
- **File**: `PostgresRepository.cs` - `UpsertBadgeRequestContractorFromSqlAsync()`

### 2. Fixed Return Value for New Record Mappings
- **Issue**: Method didn't return portal_id mappings for newly inserted records
- **Fix**: Changed return type to `List<(int SqlServerId, int PortalId)>`
- **File**: `PostgresRepository.cs`

### 3. Added portal_id Update Method
- **Issue**: No way to update `portal_id` in SQL Server after inserts
- **Fix**: Added `UpdateBadgeRequestContractorPortalIdAsync()` method
- **File**: `SqlServerRepository.cs`

### 4. Fixed Sync Query to Include Records Missing portal_id
- **Issue**: Records marked as synced but missing `portal_id` weren't being re-synced
- **Fix**: Updated query to include records with `portal_id IS NULL AND synced_to_portal = 1`
- **File**: `SqlServerRepository.cs` - `GetBadgeRequestContractorsForPortalSyncAsync()`

### 5. Fixed Portal → SQL Server Filter
- **Issue**: Missing `last_modified_by` filter could cause circular syncs
- **Fix**: Added filter `last_modified_by = 'portal' OR last_modified_by IS NULL`
- **File**: `PostgresRepository.cs` - `GetPendingBadgeRequestContractorsAsync()`

## Current Status

### SQL Server (gk.BadgeRequest_Contractor)
- **Total records for RequestIDs 1-59:** 134
- **Records with portal_id set:** 26 ✅
- **Records missing portal_id:** 108 ⏳ (waiting for parent BadgeRequest sync)

### Sync Status Breakdown
- **RequestIDs 12-24:** 26 contractors - ✅ ALL SYNCED
- **RequestIDs 25-54:** 108 contractors - ⏳ WAITING (parent BadgeRequests need to sync first)
- **RequestIDs 55-59:** 0 contractors - Ready when contractors are added

### Parent BadgeRequest Sync Status
- **RequestIDs 25-54:** 30 records - ⏳ READY TO SYNC
  - All have `synced_to_portal = False`
  - All have `last_modified_by = 'secure'`
  - All have `updated_at` > `synced_to_portal_at`
  - Sync service should pick these up

## Next Steps

The sync service is running and will:
1. ✅ Sync BadgeRequest records (RequestIDs 25-54) to PostgreSQL
   - This creates `portal_request_id` mappings
2. ✅ Sync BadgeRequest_Contractor records (108 contractors)
   - After parent records are synced, contractors can sync

## Verification Steps

Once sync completes, verify:

### In SQL Server:
```sql
-- Check all records have portal_id
SELECT COUNT(*) 
FROM gk.BadgeRequest_Contractor
WHERE RequestID BETWEEN 1 AND 59
  AND portal_id IS NULL;
-- Should return 0

-- Verify total count
SELECT COUNT(*) 
FROM gk.BadgeRequest_Contractor
WHERE RequestID BETWEEN 1 AND 59;
-- Should match PostgreSQL count
```

### In PostgreSQL:
```sql
-- Check total records
SELECT COUNT(*) 
FROM public."BadgeRequest_Contractor"
WHERE "RequestID" <= 59;
-- Should match SQL Server count (134)

-- Verify all have internal_id
SELECT COUNT(*) 
FROM public."BadgeRequest_Contractor"
WHERE "RequestID" <= 59
  AND internal_id IS NULL;
-- Should return 0 for records that came from SQL Server
```

## Expected Final State

After full sync completes:
- **SQL Server:** 134 BadgeRequest_Contractor records (all with `portal_id` set)
- **PostgreSQL:** 134 BadgeRequest_Contractor records (all with `internal_id` set)
- **Both databases:** Fully synced and matching

## Troubleshooting

If sync doesn't complete:
1. Check sync service logs for errors
2. Verify PostgreSQL connection is working
3. Check if parent BadgeRequest records (25-54) have `portal_request_id` set
4. If parent records synced but contractors didn't, reset contractor sync flags:
   ```sql
   UPDATE gk.BadgeRequest_Contractor
   SET synced_to_portal = 0, synced_to_portal_at = NULL
   WHERE RequestID BETWEEN 25 AND 54 AND portal_id IS NULL;
   ```

