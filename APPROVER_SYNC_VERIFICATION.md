# Approver Sync Verification and Setup

## Summary

The Approver sync has been configured to sync all fields from SQL Server `gk.Approver` to PostgreSQL `public.Approver` with `ApproverID` as the primary key populated from SQL Server (NOT auto-generated).

## Field Mapping Verification

All 12 fields from SQL Server `gk.Approver` are correctly mapped to PostgreSQL `public.Approver`:

| SQL Server Column | PostgreSQL Column | Type | Nullable | Notes |
|-------------------|-------------------|------|----------|-------|
| ApproverID | ApproverID | bigint | NO | PRIMARY KEY from SQL Server |
| LastName | LastName | varchar(100) | NO | |
| FirstName | FirstName | varchar(100) | NO | |
| Approver | Approver | varchar(202) | NO | |
| Title | Title | varchar(100) | YES | |
| Department | Department | varchar(100) | YES | |
| Notes | Notes | text | YES | |
| ApproverEmail | ApproverEmail | varchar(255) | YES | |
| Status | Status | varchar(50) | YES | |
| CreatedAt | CreatedAt | timestamptz | NO | |
| UpdatedAt | UpdatedAt | timestamptz | NO | |
| FacilityID | FacilityID | integer | NO | |

## Code Verification

### 1. SQL Server Repository (`SqlServerRepository.cs`)
- ✅ `GetApproversAsync()` fetches all 12 fields from `gk.Approver`
- ✅ Logs Approver data retrieved from SQL Server

### 2. PostgreSQL Repository (`PostgresRepository.cs`)
- ✅ `UpsertApproversAsync()` maps all fields correctly
- ✅ Uses `ON CONFLICT (ApproverID)` for upsert
- ✅ Handles NOT NULL constraints properly
- ✅ `DeleteOrphanedApproversAsync()` uses `bigint[]` correctly

### 3. Sync Service (`SyncService.cs`)
- ✅ `SyncApproversAsync()` is called after `SyncLookupTablesAsync()`
- ✅ Has error handling and logging
- ✅ Deletes orphaned Approvers

## Foreign Key Constraint

The `BadgeRequest.MotivaApproverID` field should reference `Approver.ApproverID`:

```sql
ALTER TABLE public."BadgeRequest" 
    DROP CONSTRAINT IF EXISTS "FK_BadgeRequest_Approver";

ALTER TABLE public."BadgeRequest"
    ADD CONSTRAINT "FK_BadgeRequest_Approver" 
    FOREIGN KEY ("MotivaApproverID") 
    REFERENCES public."Approver"("ApproverID")
    ON DELETE SET NULL
    ON UPDATE CASCADE;
```

## SQL Scripts Created

1. **`GateKeeperAgent/sql/recreate_approver_table.sql`** - Creates Approver table with correct structure
2. **`GateKeeperAgent/sql/add_approver_foreign_key.sql`** - Adds foreign key constraint
3. **`GateKeeperAgent/sql/verify_approver_table.sql`** - Verifies table structure
4. **`GateKeeperAgent/sql/drop_approver_table.sql`** - Drops Approver table

## Next Steps

1. ✅ PostgreSQL Approver table created with correct structure
2. ⏳ Add foreign key constraint (run `add_approver_foreign_key.sql`)
3. ⏳ Rebuild GateKeeperAgent service
4. ⏳ Restart service and verify sync

## Expected Log Entries After Rebuild

When the service is rebuilt and running, you should see these log entries:

1. `"Before SyncApproversAsync"` - SyncService.cs:131
2. `"SyncApproversAsync started"` - SyncService.cs:229 (or 254)
3. `"GetApproversAsync result"` - SqlServerRepository.cs:200
4. `"Approvers retrieved from SQL Server"` - SyncService.cs:235
5. `"UpsertApproversAsync entry"` - PostgresRepository.cs:656
6. `"PostgreSQL Approver table structure"` - PostgresRepository.cs:664
7. `"SQL Server Approver data"` - PostgresRepository.cs:675
8. `"Before ExecuteAsync - mapped approvers sample"` - PostgresRepository.cs:700
9. `"UpsertApproversAsync success"` - PostgresRepository.cs:708
10. `"DeleteOrphanedApproversAsync entry"` - PostgresRepository.cs:840
11. `"SyncApproversAsync completed"` - SyncService.cs:250

## Verification Queries

After sync runs, verify with these queries:

```sql
-- Check Approver count
SELECT COUNT(*) FROM public."Approver";

-- Check sample Approvers
SELECT "ApproverID", "LastName", "FirstName", "FacilityID" 
FROM public."Approver" 
LIMIT 10;

-- Verify foreign key constraint
SELECT 
    tc.constraint_name,
    kcu.column_name,
    ccu.table_name AS foreign_table_name,
    ccu.column_name AS foreign_column_name
FROM information_schema.table_constraints AS tc
JOIN information_schema.key_column_usage AS kcu
    ON tc.constraint_name = kcu.constraint_name
JOIN information_schema.constraint_column_usage AS ccu
    ON ccu.constraint_name = tc.constraint_name
WHERE tc.constraint_type = 'FOREIGN KEY'
    AND tc.table_schema = 'public'
    AND tc.table_name = 'BadgeRequest'
    AND kcu.column_name = 'MotivaApproverID';
```

