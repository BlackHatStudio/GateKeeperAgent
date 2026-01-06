-- Direct SQL script to ensure exactly 59 BadgeRequest_Contractor records are synced
-- This identifies the first 59 records by RequestID, id and ensures they sync

-- Step 1: Identify the target 59 records
-- These are the first 59 contractors ordered by RequestID, id
SELECT 
    id,
    RequestID,
    portal_id,
    CASE WHEN portal_id IS NOT NULL THEN 'Ready' ELSE 'Needs Parent Sync' END as status
FROM (
    SELECT TOP 59
        id, RequestID, portal_id
    FROM gk.BadgeRequest_Contractor
    WHERE RequestID BETWEEN 1 AND 59
    ORDER BY RequestID, id
) as Target59;

-- Step 2: Check which RequestIDs need parent BadgeRequest sync first
SELECT DISTINCT 
    br.RequestID,
    br.portal_request_id,
    CASE 
        WHEN br.portal_request_id IS NOT NULL THEN 'Parent Ready'
        WHEN br.synced_to_portal = 0 OR br.synced_to_portal IS NULL THEN 'Parent Needs Sync'
        ELSE 'Parent Issue'
    END as parent_status
FROM gk.BadgeRequest br
WHERE br.RequestID IN (
    SELECT DISTINCT RequestID
    FROM (
        SELECT TOP 59
            RequestID
        FROM gk.BadgeRequest_Contractor
        WHERE RequestID BETWEEN 1 AND 59
        ORDER BY RequestID, id
    ) as TargetRequestIDs
)
ORDER BY br.RequestID;

-- Step 3: Summary
-- After parent BadgeRequests sync, these 59 contractors should sync automatically
-- The sync service will handle this once parent mappings exist




