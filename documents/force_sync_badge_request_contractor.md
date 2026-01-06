# Force Sync BadgeRequest_Contractor - Manual Steps

Since PostgreSQL connection is timing out via MCP, here are the steps to force sync:

## Step 1: Reset SQL Server Sync Flags

```sql
-- Reset sync flags for records missing portal_id
UPDATE gk.BadgeRequest_Contractor
SET synced_to_portal = 0,
    synced_to_portal_at = NULL,
    updated_at = GETDATE()
WHERE RequestID BETWEEN 1 AND 59
  AND (portal_id IS NULL OR synced_to_portal = 0 OR synced_to_portal IS NULL);
```

## Step 2: Run the Sync Service

The sync service should now pick up these 108 records and sync them to PostgreSQL.

## Step 3: Verify PostgreSQL Records

Check PostgreSQL BadgeRequest_Contractor table:
```sql
SELECT COUNT(*) FROM public."BadgeRequest_Contractor";
```

Expected: Should match SQL Server count after sync completes.

## Step 4: Verify portal_id Mapping

After sync, all SQL Server records should have portal_id set:
```sql
SELECT COUNT(*) 
FROM gk.BadgeRequest_Contractor
WHERE RequestID BETWEEN 1 AND 59
  AND portal_id IS NULL;
```

Expected: 0 records with NULL portal_id

