-- Script to reset sync flags and prepare for full sync
-- This will allow the sync service to re-sync all records

-- SQL Server: Reset sync flags for BadgeRequest_Contractor (RequestIDs 1-59)
UPDATE gk.BadgeRequest_Contractor
SET synced_to_portal = 0,
    synced_to_portal_at = NULL,
    updated_at = GETDATE()
WHERE RequestID BETWEEN 1 AND 59;

-- Verify the reset
SELECT 
    RequestID,
    COUNT(*) as contractor_count,
    SUM(CASE WHEN synced_to_portal = 0 OR synced_to_portal IS NULL THEN 1 ELSE 0 END) as pending_sync
FROM gk.BadgeRequest_Contractor
WHERE RequestID BETWEEN 1 AND 59
GROUP BY RequestID
ORDER BY RequestID;

