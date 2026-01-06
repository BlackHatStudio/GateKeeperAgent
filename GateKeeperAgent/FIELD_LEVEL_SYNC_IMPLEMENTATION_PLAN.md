# Field-Level Unidirectional Sync Implementation Plan

## Overview
Replace bidirectional timestamp-based sync with field-level unidirectional sync based on CSV mapping (`FIELD_MAPPING_EXCEL V2.csv`).

## requestStatus Flow Summary

### Complete Lifecycle:
1. **User creates request in UI (PostgreSQL)**
   - UI/API hardcodes `requestStatus = 'pending'` ✅ (already implemented)
   - Request appears in UI as 'pending'

2. **Sync PostgreSQL → SQL Server**
   - All fields sync EXCEPT `requestStatus`
   - SQL Server INSERT hardcodes `requestStatus = 'pending'` ✅ (to be implemented)
   - Request now exists in SQL Server with 'pending' status

3. **Approver updates status in SQL Server**
   - Approver changes `requestStatus` to 'approved' or 'rejected' in SQL Server
   - This happens outside the sync system (manual update or separate approval process)

4. **Sync SQL Server → PostgreSQL**
   - Only `requestStatus` field syncs from SQL Server → PostgreSQL ✅ (to be implemented)
   - PostgreSQL `requestStatus` is updated to match SQL Server
   - UI now shows the updated status ('approved' or 'rejected')

### Key Points:
- **PostgreSQL is source of truth for:** Creating new requests (UI creates them)
- **SQL Server is source of truth for:** `requestStatus` (approvers update it there)
- **New requests:** Always start with `requestStatus = 'pending'` in both databases
- **Status updates:** Flow from SQL Server → PostgreSQL to update UI

## Critical Requirements

### ⚠️ IMPORTANT: requestStatus Default for New Requests

#### PostgreSQL (UI/API Level)
- **New BadgeRequest records in PostgreSQL MUST always have `requestStatus = 'pending'`**
- **Current Implementation:** Already hardcoded in UI/API code:
  - `badgeRequest.ts` line 159: `requestStatus: 'pending'` 
  - `route.ts` line 238: `requestStatus: 'pending'`
- This ensures the UI always shows new requests as 'pending'
- PostgreSQL has DEFAULT 'pending' constraint, but UI/API sets it explicitly

#### SQL Server (Sync Level)
- **New BadgeRequest records in SQL Server MUST always have `requestStatus = 'pending'`**
- When inserting from PostgreSQL → SQL Server, **do NOT read `requestStatus` from PostgreSQL**
- **Always hardcode `requestStatus = "pending"`** in the INSERT statement
- This ensures new requests start with the correct status regardless of PostgreSQL value
- SQL Server has DEFAULT 'pending' constraint, but we set it explicitly for clarity and to prevent edge cases

#### SQL Server → PostgreSQL Sync (Status Updates)
- **When approvers update `requestStatus` in SQL Server (e.g., 'approved' or 'rejected'), sync MUST update PostgreSQL**
- The sync from SQL Server → PostgreSQL will update the `requestStatus` field in PostgreSQL
- This ensures the UI reflects the approval status after approvers act on requests in SQL Server
- **Flow:** UI creates request (PostgreSQL) → Sync to SQL Server → Approver updates status in SQL Server → Sync back to PostgreSQL → UI shows updated status

## Current State Analysis

### BadgeRequest Table
- **Current:** Full bidirectional sync with timestamp-based conflict resolution
- **Methods:**
  - `SyncBadgeRequestsToSqlAsync()` - syncs all fields PostgreSQL → SQL Server when PG is newer
  - `SyncBadgeRequestsFromSqlAsync()` - syncs all fields SQL Server → PostgreSQL when SQL is newer
  - `UpsertBadgeRequestFromSqlAsync()` - updates ALL fields in PostgreSQL
  - `UpdateBadgeRequestAsync()` - updates ALL fields in SQL Server

### BadgeRequest_Contractor Table
- **Current:** Similar bidirectional sync pattern
- **Methods:**
  - `SyncBadgeRequestContractorsToSqlAsync()` - syncs all fields PostgreSQL → SQL Server
  - `SyncBadgeRequestContractorsFromSqlAsync()` - syncs all fields SQL Server → PostgreSQL

## New Requirements (from CSV)

### BadgeRequest Field Mapping

| Field | Direction | Notes |
|-------|-----------|-------|
| RequestID | postgres → sqlserver | Always sync |
| MotivaApproverID | postgres → sqlserver | Always sync |
| **requestStatus** | **sqlserver → postgres** | **Only sync this direction** |
| RequestType | postgres → sqlserver | Always sync |
| JobStart | postgres → sqlserver | Always sync |
| JobEnd | postgres → sqlserver | Always sync |
| JobDescription | postgres → sqlserver | Always sync |
| AfterHours | postgres → sqlserver | Always sync |
| ISNetStatus | postgres → sqlserver | Always sync |
| WorkDepartment | postgres → sqlserver | Always sync |
| companyID | postgres → sqlserver | Always sync |
| SubContractor | postgres → sqlserver | Always sync |
| created_at | postgres → sqlserver | Always sync |
| updated_at | postgres → sqlserver | Always sync |
| facilityID | postgres → sqlserver | Always sync |
| submitted_by_user_id | postgres → sqlserver | Always sync |
| synced_to_secure | **remove mapping** | Don't sync |
| synced_to_secure_at | **remove mapping** | Don't sync |
| last_modified_by | postgres → sqlserver | Always sync |
| sync_version | **remove mapping** | Don't sync |

### BadgeRequest_Contractor Field Mapping

| Field | Direction | Notes |
|-------|-----------|-------|
| id | postgres → sqlserver | Always sync |
| RequestID | postgres → sqlserver | Always sync |
| ContractorID | postgres → sqlserver | Always sync |
| lastName | postgres → sqlserver | Always sync |
| firstName | postgres → sqlserver | Always sync |
| contractorname | postgres → sqlserver | Always sync |
| AccessTypeID | postgres → sqlserver | Always sync |
| vehicle_type | postgres → sqlserver | Always sync |
| vehicle_color | postgres → sqlserver | Always sync |
| vehicle_license_plate | postgres → sqlserver | Always sync |
| GateID | postgres → sqlserver | Always sync |
| created_at | postgres → sqlserver | Always sync |
| updated_at | postgres → sqlserver | Always sync |
| **processedDate** | **sqlserver → postgres** | **Only sync this direction** |
| **badgeProcessor** | **sqlserver → postgres** | **Only sync this direction** |
| **badgeAction** | **sqlserver → postgres** | **Only sync this direction** |

## Implementation Plan

### Phase 1: Create Field Mapping Configuration

**File:** `BadgeRequestFieldMapping.cs` (new)

```csharp
public enum SyncDirection
{
    PostgresToSqlServer,
    SqlServerToPostgres,
    RemoveMapping  // Don't sync this field
}

public class BadgeRequestFieldMapping
{
    public static Dictionary<string, SyncDirection> FieldDirections = new()
    {
        { "RequestID", SyncDirection.PostgresToSqlServer },
        { "MotivaApproverID", SyncDirection.PostgresToSqlServer },
        { "requestStatus", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE
        { "RequestType", SyncDirection.PostgresToSqlServer },
        { "JobStart", SyncDirection.PostgresToSqlServer },
        { "JobEnd", SyncDirection.PostgresToSqlServer },
        { "JobDescription", SyncDirection.PostgresToSqlServer },
        { "AfterHours", SyncDirection.PostgresToSqlServer },
        { "ISNetStatus", SyncDirection.PostgresToSqlServer },
        { "WorkDepartment", SyncDirection.PostgresToSqlServer },
        { "companyID", SyncDirection.PostgresToSqlServer },
        { "SubContractor", SyncDirection.PostgresToSqlServer },
        { "created_at", SyncDirection.PostgresToSqlServer },
        { "updated_at", SyncDirection.PostgresToSqlServer },
        { "facilityID", SyncDirection.PostgresToSqlServer },
        { "submitted_by_user_id", SyncDirection.PostgresToSqlServer },
        { "synced_to_secure", SyncDirection.RemoveMapping },
        { "synced_to_secure_at", SyncDirection.RemoveMapping },
        { "last_modified_by", SyncDirection.PostgresToSqlServer },
        { "sync_version", SyncDirection.RemoveMapping }
    };
}

public class BadgeRequestContractorFieldMapping
{
    public static Dictionary<string, SyncDirection> FieldDirections = new()
    {
        { "id", SyncDirection.PostgresToSqlServer },
        { "RequestID", SyncDirection.PostgresToSqlServer },
        { "ContractorID", SyncDirection.PostgresToSqlServer },
        { "lastName", SyncDirection.PostgresToSqlServer },
        { "firstName", SyncDirection.PostgresToSqlServer },
        { "contractorname", SyncDirection.PostgresToSqlServer },
        { "AccessTypeID", SyncDirection.PostgresToSqlServer },
        { "vehicle_type", SyncDirection.PostgresToSqlServer },
        { "vehicle_color", SyncDirection.PostgresToSqlServer },
        { "vehicle_license_plate", SyncDirection.PostgresToSqlServer },
        { "GateID", SyncDirection.PostgresToSqlServer },
        { "created_at", SyncDirection.PostgresToSqlServer },
        { "updated_at", SyncDirection.PostgresToSqlServer },
        { "processedDate", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE
        { "badgeProcessor", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE
        { "badgeAction", SyncDirection.SqlServerToPostgres }      // SPECIAL CASE
    };
}
```

### Phase 2: Create Partial Update Methods

#### 2.1 PostgresRepository.cs - New Methods

**Method:** `UpdateBadgeRequestFieldsFromPostgresAsync(dynamic pgBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in SQL Server BadgeRequest
- Used for PostgreSQL → SQL Server sync (updates SQL Server with PG fields)
- **Important:** Does NOT update `requestStatus` (it syncs the other direction)

**Method:** `UpdateBadgeRequestFieldsFromSqlAsync(dynamic sqlBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in PostgreSQL BadgeRequest
- Used for SQL Server → PostgreSQL sync (updates PostgreSQL with SQL fields)
- **Special handling:** `requestStatus` normalization (lowercase)

**Method:** `UpdateBadgeRequestContractorFieldsFromPostgresAsync(dynamic pgBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in PostgreSQL BadgeRequest_Contractor

**Method:** `UpdateBadgeRequestContractorFieldsFromSqlAsync(dynamic sqlBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in PostgreSQL BadgeRequest_Contractor
- **Special handling:** `processedDate`, `badgeProcessor`, `badgeAction`

#### 2.2 SqlServerRepository.cs - New Methods

**Method:** `UpdateBadgeRequestFieldsFromPostgresAsync(dynamic pgBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in SQL Server BadgeRequest
- Used for PostgreSQL → SQL Server sync

**Method:** `UpdateBadgeRequestContractorFieldsFromPostgresAsync(dynamic pgBr, IEnumerable<string> fieldsToSync)`
- Updates only specified fields in SQL Server BadgeRequest_Contractor

**Method:** `GetBadgeRequestFieldsForReverseSyncAsync(IEnumerable<string> fieldsToSync)`
- Selects only specified fields from SQL Server BadgeRequest
- Used to get fields that sync SQL → PostgreSQL (e.g., `requestStatus`)

**Method:** `GetBadgeRequestContractorFieldsForReverseSyncAsync(IEnumerable<string> fieldsToSync)`
- Selects only specified fields from SQL Server BadgeRequest_Contractor
- Used to get fields that sync SQL → PostgreSQL (e.g., `processedDate`, `badgeProcessor`, `badgeAction`)

### Phase 3: Refactor SyncService.cs

#### 3.1 Replace `SyncBadgeRequestsToSqlAsync()`

**Old Logic:**
- Get all BadgeRequests
- Compare timestamps
- If PG newer → update ALL fields in SQL Server
- If SQL newer → skip

**New Logic:**
- Get all BadgeRequests from PostgreSQL
- For each record:
  - Get fields that sync `postgres → sqlserver` from mapping
  - If SQL Server record exists:
    - Update only those fields in SQL Server (partial UPDATE)
  - If SQL Server record doesn't exist:
    - INSERT with only `postgres → sqlserver` fields (exclude `requestStatus` from PostgreSQL source)
    - **Explicitly set `requestStatus = 'pending'`** in SQL Server INSERT (default for new requests)

**Key Changes:**
- Remove timestamp comparison logic
- Use field-level mapping to determine which fields to sync
- Always sync `postgres → sqlserver` fields (no timestamp check)

#### 3.2 Replace `SyncBadgeRequestsFromSqlAsync()`

**Old Logic:**
- Get all BadgeRequests from SQL Server
- Compare timestamps
- If SQL newer → update ALL fields in PostgreSQL
- If PG newer → skip (unless requestStatus differs)

**New Logic:**
- Get fields that sync `sqlserver → postgres` from mapping (only `requestStatus`)
- Get BadgeRequests from SQL Server with only those fields
- For each record:
  - Update only `requestStatus` in PostgreSQL (partial UPDATE)
  - Normalize `requestStatus` to lowercase for PostgreSQL CHECK constraint
  - No timestamp comparison needed - always sync when SQL Server has a value

**Key Changes:**
- Remove timestamp comparison logic
- Only sync `requestStatus` field
- Always sync (no timestamp check) - when approvers update status in SQL Server, it flows to PostgreSQL
- **Purpose:** Ensure UI reflects approval status after approvers act on requests in SQL Server

#### 3.3 Replace `SyncBadgeRequestContractorsToSqlAsync()`

**Old Logic:**
- Similar bidirectional pattern

**New Logic:**
- Get all BadgeRequest_Contractors from PostgreSQL
- Get fields that sync `postgres → sqlserver` (all except `processedDate`, `badgeProcessor`, `badgeAction`)
- Update/Insert only those fields in SQL Server

#### 3.4 Replace `SyncBadgeRequestContractorsFromSqlAsync()`

**Old Logic:**
- Similar bidirectional pattern

**New Logic:**
- Get fields that sync `sqlserver → postgres` (`processedDate`, `badgeProcessor`, `badgeAction`)
- Get BadgeRequest_Contractors from SQL Server with only those fields
- Update only those fields in PostgreSQL

### Phase 4: Remove Old Methods

**Deprecate/Remove:**
- Old `UpsertBadgeRequestFromSqlAsync()` - replace with partial update method
- Old `UpdateBadgeRequestAsync()` - replace with partial update method
- Timestamp comparison logic in SyncService
- `GetBadgeRequestsForReverseSyncAsync()` - replace with field-specific version

### Phase 5: Update INSERT Methods

#### 5.1 `InsertBadgeRequestAsync()` in SqlServerRepository.cs

**Current:** 
- Inserts all fields including `requestStatus` from PostgreSQL source
- Line 223: `requestStatus = (string?)(br.requestStatus?.ToString() ?? "pending")` - reads from PostgreSQL, defaults to "pending" if null

**New:** 
- Only insert fields that sync `postgres → sqlserver`
- **Exclude `requestStatus` from PostgreSQL source** (it syncs SQL → PostgreSQL, not the other direction)
- **Always explicitly set `requestStatus = 'pending'`** in SQL Server INSERT statement
  - Change line 223 from: `requestStatus = (string?)(br.requestStatus?.ToString() ?? "pending")`
  - To: `requestStatus = "pending"` (hardcoded, don't read from PostgreSQL)
  - This ensures new requests always start with 'pending' status regardless of PostgreSQL value
  - SQL Server has DEFAULT 'pending' constraint, but we'll set it explicitly for clarity and consistency
  - Example: `requestStatus = "pending"` in INSERT VALUES clause (hardcoded string literal)

#### 5.2 `InsertBadgeRequestContractorAsync()` in SqlServerRepository.cs

**Current:** Inserts all fields

**New:**
- Only insert fields that sync `postgres → sqlserver`
- Exclude `processedDate`, `badgeProcessor`, `badgeAction`

## Implementation Steps

### Step 1: Create Field Mapping Classes
1. Create `BadgeRequestFieldMapping.cs`
2. Create `BadgeRequestContractorFieldMapping.cs`
3. Add unit tests to verify mapping correctness

### Step 2: Create Partial Update Methods in PostgresRepository.cs
1. Implement `UpdateBadgeRequestFieldsFromPostgresAsync()`
2. Implement `UpdateBadgeRequestFieldsFromSqlAsync()` (with requestStatus normalization)
3. Implement `UpdateBadgeRequestContractorFieldsFromPostgresAsync()`
4. Implement `UpdateBadgeRequestContractorFieldsFromSqlAsync()`
5. Add instrumentation logs for debugging

### Step 3: Create Partial Update Methods in SqlServerRepository.cs
1. Implement `UpdateBadgeRequestFieldsFromPostgresAsync()`
2. Implement `UpdateBadgeRequestContractorFieldsFromPostgresAsync()`
3. Implement `GetBadgeRequestFieldsForReverseSyncAsync()`
4. Implement `GetBadgeRequestContractorFieldsForReverseSyncAsync()`
5. Add instrumentation logs for debugging

### Step 4: Refactor SyncService.cs
1. Update `SyncBadgeRequestsToSqlAsync()` - remove timestamp logic, use field mapping
2. Update `SyncBadgeRequestsFromSqlAsync()` - remove timestamp logic, only sync requestStatus
3. Update `SyncBadgeRequestContractorsToSqlAsync()` - use field mapping
4. Update `SyncBadgeRequestContractorsFromSqlAsync()` - use field mapping
5. Add instrumentation logs for debugging

### Step 5: Update INSERT Methods
1. Update `InsertBadgeRequestAsync()` - exclude requestStatus from PostgreSQL source, but **always set 'pending'** in SQL Server
   - **Current code (line 223):** `requestStatus = (string?)(br.requestStatus?.ToString() ?? "pending")` - reads from PostgreSQL
   - **New code:** `requestStatus = "pending"` - hardcoded, never read from PostgreSQL
   - When inserting new BadgeRequest from PostgreSQL → SQL Server, do NOT map `requestStatus` from PostgreSQL
   - Instead, explicitly set `requestStatus = 'pending'` in SQL Server INSERT statement (hardcoded string literal)
   - This ensures new requests always start with 'pending' status regardless of what PostgreSQL has
   - SQL Server has DEFAULT 'pending' constraint, but we'll set it explicitly for clarity and to prevent any edge cases
   - **Test:** Verify that even if PostgreSQL has `requestStatus = 'approved'`, new SQL Server record gets `requestStatus = 'pending'`
2. Update `InsertBadgeRequestContractorAsync()` - exclude processedDate, badgeProcessor, badgeAction
   - These fields sync SQL → PostgreSQL, so don't insert them when creating from PostgreSQL
   - They will be NULL initially and populated later when synced from SQL Server

### Step 6: Testing & Verification
1. Test PostgreSQL → SQL Server sync (all fields except requestStatus)
   - **Verify:** New BadgeRequest inserts have `requestStatus = 'pending'` in SQL Server (hardcoded, not from PostgreSQL)
   - **Verify:** Existing BadgeRequest updates do NOT overwrite `requestStatus` in SQL Server (it syncs the other direction)
2. Test SQL Server → PostgreSQL sync (only requestStatus)
   - **Verify:** `requestStatus` updates from SQL Server to PostgreSQL when approvers change it
   - **Verify:** `requestStatus` normalization (lowercase) works correctly
   - **Critical Test:** Update `requestStatus` to 'approved' in SQL Server → verify it syncs to PostgreSQL → verify UI shows 'approved'
3. Test BadgeRequest_Contractor sync both directions
   - **Verify:** `processedDate`, `badgeProcessor`, `badgeAction` sync SQL → PostgreSQL only
4. Verify removed fields (synced_to_secure, sync_version) are not synced
5. Verify requestStatus normalization (lowercase)
6. Run full sync cycle and verify logs
7. **Critical Test:** Create new BadgeRequest in PostgreSQL → verify it inserts to SQL Server with `requestStatus = 'pending'`
8. **Critical Test:** Full flow - Create request in UI (PostgreSQL) → Sync to SQL Server → Approver updates to 'approved' in SQL Server → Sync back to PostgreSQL → Verify UI shows 'approved'

### Step 7: Cleanup
1. Remove deprecated methods
2. Remove timestamp comparison code
3. Update documentation
4. Remove old instrumentation logs (after verification)

## Key Benefits

1. **Simpler Logic:** No timestamp comparison needed
2. **Predictable:** Each field syncs in one direction only
3. **Performance:** Only sync necessary fields
4. **Maintainable:** Field mapping is explicit and centralized
5. **Debuggable:** Clear separation of sync directions

## Migration Notes

- **Backward Compatibility:** Old methods can be kept temporarily with `[Obsolete]` attribute
- **Data Consistency:** Ensure existing records are synced correctly before removing old methods
- **Testing:** Test with real data to verify field-level sync works correctly

## Risk Mitigation

1. **Data Loss Risk:** Test thoroughly with backup data first
2. **Performance Risk:** Partial updates should be faster (fewer fields)
3. **Sync Conflicts:** Field-level sync eliminates conflicts (each field has one source of truth)
