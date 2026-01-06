-- Migration Script: Update SQL Server BadgeRequest.RequestID to match Postgres RequestID
-- This script updates SQL Server RequestID values to use Postgres RequestID as source of truth
-- 
-- IMPORTANT: 
-- 1. Run remove-identity-from-badgerequest-requestid.sql FIRST to remove IDENTITY
-- 2. Backup database before running this script
-- 3. Run this script during maintenance window
-- 4. Verify data integrity after migration
-- 5. Test on non-production environment first

USE [GateKeeperV2];
GO

SET NOCOUNT ON;
GO

PRINT '=== BadgeRequest RequestID Migration Script ===';
PRINT 'Started at: ' + CONVERT(VARCHAR, GETDATE(), 120);
GO

BEGIN TRANSACTION;
GO

-- Step 1: Verify current state and that IDENTITY has been removed
PRINT '';
PRINT 'Step 1: Verifying current state...';

-- Check if RequestID is still IDENTITY
DECLARE @isIdentity BIT;
SELECT @isIdentity = is_identity
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'gk'
    AND t.name = 'BadgeRequest'
    AND c.name = 'RequestID';

IF @isIdentity = 1
BEGIN
    PRINT '  ERROR: RequestID is still IDENTITY';
    PRINT '  Please run remove-identity-from-badgerequest-requestid.sql FIRST';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Migration FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  RequestID is NOT IDENTITY - proceeding with migration';
END

DECLARE @sqlCount INT;
DECLARE @pgMappedCount INT;
DECLARE @orphanedCount INT;

SELECT @sqlCount = COUNT(*) FROM gk.BadgeRequest;
SELECT @pgMappedCount = COUNT(*) FROM gk.BadgeRequest WHERE portal_request_id IS NOT NULL;
SELECT @orphanedCount = COUNT(*) FROM gk.BadgeRequest WHERE portal_request_id IS NULL;

PRINT '  SQL Server BadgeRequest records: ' + CAST(@sqlCount AS VARCHAR);
PRINT '  Records with portal_request_id: ' + CAST(@pgMappedCount AS VARCHAR);
PRINT '  Records without portal_request_id (orphaned): ' + CAST(@orphanedCount AS VARCHAR);

IF @orphanedCount > 0
BEGIN
    PRINT '  WARNING: Found ' + CAST(@orphanedCount AS VARCHAR) + ' orphaned records without portal_request_id';
    PRINT '  These records will need manual handling';
END
GO

-- Step 2: Check for potential conflicts (SQL RequestID that would conflict with new values)
PRINT '';
PRINT 'Step 2: Checking for potential RequestID conflicts...';

-- Find SQL RequestIDs that would conflict with target Postgres RequestIDs
SELECT 
    br.RequestID AS CurrentSQLRequestID,
    br.portal_request_id AS TargetPostgresRequestID,
    conflict.RequestID AS ConflictingSQLRequestID
INTO #Conflicts
FROM gk.BadgeRequest br
INNER JOIN gk.BadgeRequest conflict 
    ON conflict.RequestID = br.portal_request_id
WHERE br.RequestID != br.portal_request_id;

DECLARE @conflictCount INT;
SELECT @conflictCount = COUNT(*) FROM #Conflicts;

IF @conflictCount > 0
BEGIN
    PRINT '  WARNING: Found ' + CAST(@conflictCount AS VARCHAR) + ' potential conflicts';
    PRINT '  These records need special handling (temporary ID assignment)';
    
    -- Show conflicts
    SELECT * FROM #Conflicts;
END
ELSE
BEGIN
    PRINT '  No conflicts found - safe to proceed';
END
GO

-- Step 3: Create backup table for rollback
PRINT '';
PRINT 'Step 3: Creating backup table...';

IF OBJECT_ID('gk.BadgeRequest_RequestID_Backup', 'U') IS NOT NULL
    DROP TABLE gk.BadgeRequest_RequestID_Backup;
GO

SELECT 
    RequestID AS OldRequestID,
    portal_request_id AS NewRequestID,
    GETDATE() AS BackupDate
INTO gk.BadgeRequest_RequestID_Backup
FROM gk.BadgeRequest
WHERE portal_request_id IS NOT NULL;

PRINT '  Backup table created: gk.BadgeRequest_RequestID_Backup';
PRINT '  Backup records: ' + CAST(@@ROWCOUNT AS VARCHAR);
GO

-- Step 4: Update BadgeRequest_Contractor.RequestID first (to avoid FK violations)
PRINT '';
PRINT 'Step 4: Updating BadgeRequest_Contractor.RequestID...';

-- Update BadgeRequest_Contractor to use new RequestID values
UPDATE brc
SET brc.RequestID = br.portal_request_id
FROM gk.BadgeRequest_Contractor brc
INNER JOIN gk.BadgeRequest br ON brc.RequestID = br.RequestID
WHERE br.portal_request_id IS NOT NULL
    AND br.RequestID != br.portal_request_id;

DECLARE @contractorUpdated INT = @@ROWCOUNT;
PRINT '  Updated BadgeRequest_Contractor records: ' + CAST(@contractorUpdated AS VARCHAR);
GO

-- Step 5: Update BadgeRequest_Gate.RequestID if table exists
PRINT '';
PRINT 'Step 5: Updating BadgeRequest_Gate.RequestID...';

IF OBJECT_ID('gk.BadgeRequest_Gate', 'U') IS NOT NULL
BEGIN
    UPDATE brg
    SET brg.RequestID = br.portal_request_id
    FROM gk.BadgeRequest_Gate brg
    INNER JOIN gk.BadgeRequest br ON brg.RequestID = br.RequestID
    WHERE br.portal_request_id IS NOT NULL
        AND br.RequestID != br.portal_request_id;
    
    DECLARE @gateUpdated INT = @@ROWCOUNT;
    PRINT '  Updated BadgeRequest_Gate records: ' + CAST(@gateUpdated AS VARCHAR);
END
ELSE
BEGIN
    PRINT '  BadgeRequest_Gate table not found - skipping';
END
GO

-- Step 6: Update BadgeRequest_History.RequestID if table exists
PRINT '';
PRINT 'Step 6: Updating BadgeRequest_History.RequestID...';

IF OBJECT_ID('gk.BadgeRequest_History', 'U') IS NOT NULL
BEGIN
    UPDATE brh
    SET brh.RequestID = br.portal_request_id
    FROM gk.BadgeRequest_History brh
    INNER JOIN gk.BadgeRequest br ON brh.RequestID = br.RequestID
    WHERE br.portal_request_id IS NOT NULL
        AND br.RequestID != br.portal_request_id;
    
    DECLARE @historyUpdated INT = @@ROWCOUNT;
    PRINT '  Updated BadgeRequest_History records: ' + CAST(@historyUpdated AS VARCHAR);
END
ELSE
BEGIN
    PRINT '  BadgeRequest_History table not found - skipping';
END
GO

-- Step 7: Handle conflicts by temporarily assigning negative IDs
PRINT '';
PRINT 'Step 7: Handling RequestID conflicts...';

-- For records where SQL RequestID conflicts with target Postgres RequestID,
-- temporarily assign negative IDs, then update to correct values
DECLARE @tempId INT = -1000000;

UPDATE br
SET br.RequestID = @tempId
FROM gk.BadgeRequest br
INNER JOIN #Conflicts c ON br.RequestID = c.CurrentSQLRequestID;

DECLARE @conflictsHandled INT = @@ROWCOUNT;
IF @conflictsHandled > 0
BEGIN
    PRINT '  Temporarily moved ' + CAST(@conflictsHandled AS VARCHAR) + ' conflicting records to negative IDs';
    
    -- Now update them to correct values
    UPDATE br
    SET br.RequestID = br.portal_request_id
    FROM gk.BadgeRequest br
    WHERE br.RequestID < 0
        AND br.portal_request_id IS NOT NULL;
    
    PRINT '  Updated ' + CAST(@@ROWCOUNT AS VARCHAR) + ' records to correct RequestID values';
END
ELSE
BEGIN
    PRINT '  No conflicts to handle';
END
GO

-- Step 8: Update BadgeRequest.RequestID for non-conflicting records
PRINT '';
PRINT 'Step 8: Updating BadgeRequest.RequestID...';

UPDATE br
SET br.RequestID = br.portal_request_id
FROM gk.BadgeRequest br
WHERE br.portal_request_id IS NOT NULL
    AND br.RequestID != br.portal_request_id
    AND br.RequestID > 0; -- Skip already handled conflicts

DECLARE @badgeRequestUpdated INT = @@ROWCOUNT;
PRINT '  Updated BadgeRequest records: ' + CAST(@badgeRequestUpdated AS VARCHAR);
GO

-- Step 9: Verify migration
PRINT '';
PRINT 'Step 9: Verifying migration...';

DECLARE @mismatchedCount INT;
SELECT @mismatchedCount = COUNT(*)
FROM gk.BadgeRequest
WHERE portal_request_id IS NOT NULL
    AND RequestID != portal_request_id;

IF @mismatchedCount > 0
BEGIN
    PRINT '  ERROR: ' + CAST(@mismatchedCount AS VARCHAR) + ' records still have mismatched RequestID';
    PRINT '  Rolling back transaction...';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Migration FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  Verification passed - all RequestID values match portal_request_id';
END
GO

-- Step 10: Verify referential integrity
PRINT '';
PRINT 'Step 10: Verifying referential integrity...';

DECLARE @fkViolations INT;
SELECT @fkViolations = COUNT(*)
FROM gk.BadgeRequest_Contractor brc
LEFT JOIN gk.BadgeRequest br ON brc.RequestID = br.RequestID
WHERE br.RequestID IS NULL;

IF @fkViolations > 0
BEGIN
    PRINT '  ERROR: ' + CAST(@fkViolations AS VARCHAR) + ' FK violations found in BadgeRequest_Contractor';
    PRINT '  Rolling back transaction...';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Migration FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  Referential integrity verified';
END
GO

-- Commit transaction
IF @@TRANCOUNT > 0
    COMMIT TRANSACTION;
GO

PRINT '';
PRINT '=== Migration Completed Successfully ===';
PRINT 'Completed at: ' + CONVERT(VARCHAR, GETDATE(), 120);
PRINT '';
PRINT 'Next Steps:';
PRINT '1. Verify data integrity manually';
PRINT '2. Run schema change script to remove IDENTITY from RequestID';
PRINT '3. Update sync engine code';
PRINT '4. Test sync in both directions';
GO

-- Cleanup
DROP TABLE IF EXISTS #Conflicts;
GO

