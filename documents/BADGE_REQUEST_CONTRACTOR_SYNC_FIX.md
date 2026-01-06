# BadgeRequest_Contractor Sync Fix - Summary

## Issues Fixed

### 1. SQL Server → PostgreSQL Sync Matching Logic (CRITICAL BUG FIXED)

**Problem**: The UPDATE query was incorrectly matching on `internal_id = @id` instead of matching on PostgreSQL `id = portal_id`.

**Fix**: Changed the WHERE clause to match on PostgreSQL `id = @PortalId` where `portal_id` contains the PostgreSQL id value.

**Location**: `PostgresRepository.cs` - `UpsertBadgeRequestContractorFromSqlAsync()`

**Before**:
```csharp
WHERE "internal_id" = @id;  // WRONG - @id is SQL Server id
```

**After**:
```csharp
WHERE "id" = @PortalId  // CORRECT - matches PostgreSQL id using portal_id value
  AND ("sync_version" < @SyncVersion OR "last_modified_by" = 'secure' OR "sync_version" IS NULL);
```

### 2. Return Value for New Record Mappings

**Problem**: When inserting new records in PostgreSQL, the method didn't return the mapping information needed to update `portal_id` in SQL Server.

**Fix**: Changed return type to `List<(int SqlServerId, int PortalId)>` and track all newly inserted records.

**Location**: 
- `PostgresRepository.cs` - `UpsertBadgeRequestContractorFromSqlAsync()` - now returns mappings
- `SyncService.cs` - `SyncBadgeRequestContractorsToPortalAsync()` - now updates `portal_id` in SQL Server after inserts

### 3. SQL Server portal_id Update Method

**Problem**: No method existed to update `portal_id` in SQL Server after inserting a new record in PostgreSQL.

**Fix**: Added `UpdateBadgeRequestContractorPortalIdAsync()` method.

**Location**: `SqlServerRepository.cs`

```csharp
public async Task UpdateBadgeRequestContractorPortalIdAsync(int sqlServerId, int portalId)
{
    using var conn = CreateConnection();
    await conn.ExecuteAsync(@"
        UPDATE gk.BadgeRequest_Contractor
        SET portal_id = @PortalId
        WHERE id = @SqlServerId",
        new { SqlServerId = sqlServerId, PortalId = portalId });
}
```

### 4. Sync Query Optimization

**Problem**: Using `GetAllBadgeRequestContractorsForPortalSyncAsync()` was syncing ALL records instead of just pending ones.

**Fix**: Changed to use `GetBadgeRequestContractorsForPortalSyncAsync()` which filters by:
- `synced_to_portal = 0 OR synced_to_portal IS NULL`
- `updated_at > COALESCE(synced_to_portal_at, '1900-01-01')`
- `last_modified_by = 'secure'`

**Location**: `SyncService.cs` - `SyncBadgeRequestContractorsToPortalAsync()`

### 5. Portal → SQL Server Sync Filter

**Problem**: PostgreSQL query didn't filter by `last_modified_by`, potentially syncing records that came from SQL Server back to SQL Server.

**Fix**: Added filter to only sync records where `last_modified_by = 'portal' OR last_modified_by IS NULL`.

**Location**: `PostgresRepository.cs` - `GetPendingBadgeRequestContractorsAsync()`

## Sync Flow Summary

### Portal → SQL Server (PostgreSQL → SQL Server)

1. **Query**: Get pending records from PostgreSQL where:
   - `synced_to_secure = false OR NULL`
   - `updated_at > synced_to_secure_at OR synced_to_secure_at IS NULL`
   - `last_modified_by = 'portal' OR NULL`

2. **For each record**:
   - If `internal_id IS NULL` → INSERT into SQL Server, store PostgreSQL `id` in SQL Server `portal_id`
   - If `internal_id IS NOT NULL` → UPDATE in SQL Server where `portal_id = PostgreSQL.id`
   - Mark as synced in PostgreSQL

3. **Key Mapping**: 
   - PostgreSQL `id` → SQL Server `portal_id`
   - SQL Server `id` → PostgreSQL `internal_id`

### SQL Server → Portal (SQL Server → PostgreSQL)

1. **Query**: Get pending records from SQL Server where:
   - `synced_to_portal = 0 OR NULL`
   - `updated_at > synced_to_portal_at OR synced_to_portal_at IS NULL`
   - `last_modified_by = 'secure'`

2. **For each record**:
   - If `portal_id IS NULL` → INSERT into PostgreSQL, store SQL Server `id` in PostgreSQL `internal_id`
   - If `portal_id IS NOT NULL` → UPDATE in PostgreSQL where `id = portal_id`
   - Update SQL Server `portal_id` if new record was inserted
   - Mark as synced in SQL Server

3. **Key Mapping**:
   - SQL Server `id` → PostgreSQL `internal_id`
   - PostgreSQL `id` → SQL Server `portal_id`

## Key Points

- **Sync Key**: The `id` field in each database is the primary sync identifier
- **Cross-Reference**: 
  - `internal_id` (Postgres) stores SQL Server's `id`
  - `portal_id` (SQL Server) stores PostgreSQL's `id`
- **Conflict Resolution**: Uses `sync_version` and `last_modified_by` to prevent circular updates
- **Batch Processing**: Processes in batches of 500 records to avoid memory issues
- **Bidirectional**: Both directions work independently with proper filtering

## Testing Checklist

- [x] Fixed SQL Server → PostgreSQL UPDATE matching logic
- [x] Fixed return value to track new record mappings
- [x] Added method to update portal_id in SQL Server
- [x] Changed to use filtered sync query (pending records only)
- [x] Added last_modified_by filter to Portal → SQL Server query
- [ ] Test INSERT from Portal → SQL Server (new record)
- [ ] Test UPDATE from Portal → SQL Server (existing record)
- [ ] Test INSERT from SQL Server → Portal (new record)
- [ ] Test UPDATE from SQL Server → Portal (existing record)
- [ ] Verify portal_id and internal_id mappings are maintained correctly
- [ ] Verify sync flags are properly set after sync

## Files Modified

1. `GateKeeperAgent/GateKeeperAgent/PostgresRepository.cs`
   - Fixed `UpsertBadgeRequestContractorFromSqlAsync()` matching logic
   - Changed return type to include new record mappings
   - Added filter for `last_modified_by` in `GetPendingBadgeRequestContractorsAsync()`

2. `GateKeeperAgent/GateKeeperAgent/SyncService.cs`
   - Updated `SyncBadgeRequestContractorsToPortalAsync()` to use filtered query
   - Added logic to update `portal_id` in SQL Server after inserts
   - Improved batch processing and error handling

3. `GateKeeperAgent/GateKeeperAgent/SqlServerRepository.cs`
   - Added `UpdateBadgeRequestContractorPortalIdAsync()` method

