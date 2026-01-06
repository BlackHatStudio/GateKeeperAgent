-- Schema Change Script: Remove IDENTITY from BadgeRequest.RequestID
-- This script removes the IDENTITY property from RequestID so it can accept Postgres-generated values
-- 
-- IMPORTANT: 
-- 1. Run migrate-badgerequest-requestid.sql FIRST
-- 2. Backup database before running this script
-- 3. Run during maintenance window
-- 4. Test on non-production environment first

USE [GateKeeperV2];
GO

SET NOCOUNT ON;
GO

PRINT '=== Remove IDENTITY from BadgeRequest.RequestID ===';
PRINT 'Started at: ' + CONVERT(VARCHAR, GETDATE(), 120);
GO

BEGIN TRANSACTION;
GO

-- Step 1: Verify RequestID is currently IDENTITY
PRINT '';
PRINT 'Step 1: Verifying current RequestID definition...';

DECLARE @isIdentity BIT;
SELECT @isIdentity = is_identity
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'gk'
    AND t.name = 'BadgeRequest'
    AND c.name = 'RequestID';

IF @isIdentity = 0
BEGIN
    PRINT '  RequestID is already NOT IDENTITY - nothing to do';
    IF @@TRANCOUNT > 0
        COMMIT TRANSACTION;
    RETURN;
END
ELSE
BEGIN
    PRINT '  RequestID is currently IDENTITY - proceeding with removal';
END
GO

-- Step 2: Get current column definition
PRINT '';
PRINT 'Step 2: Capturing current column definition...';

-- We'll need to recreate the column with same properties except IDENTITY
-- RequestID is INT NOT NULL PRIMARY KEY

-- Step 3: Drop foreign key constraints that reference RequestID
PRINT '';
PRINT 'Step 3: Dropping foreign key constraints...';

DECLARE @fkName NVARCHAR(128);
DECLARE @fkTable NVARCHAR(128);
DECLARE @fkSchema NVARCHAR(128);
DECLARE @dropFkSQL NVARCHAR(MAX);

DECLARE fk_cursor CURSOR FOR
SELECT 
    fk.name,
    OBJECT_SCHEMA_NAME(fk.parent_object_id),
    OBJECT_NAME(fk.parent_object_id)
FROM sys.foreign_keys fk
INNER JOIN sys.foreign_key_columns fc ON fk.object_id = fc.constraint_object_id
WHERE OBJECT_SCHEMA_NAME(fk.referenced_object_id) = 'gk'
    AND OBJECT_NAME(fk.referenced_object_id) = 'BadgeRequest'
    AND COL_NAME(fc.referenced_object_id, fc.referenced_column_id) = 'RequestID';

OPEN fk_cursor;
FETCH NEXT FROM fk_cursor INTO @fkName, @fkSchema, @fkTable;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @dropFkSQL = 'ALTER TABLE [' + @fkSchema + '].[' + @fkTable + '] DROP CONSTRAINT [' + @fkName + ']';
    EXEC sp_executesql @dropFkSQL;
    PRINT '  Dropped FK: ' + @fkSchema + '.' + @fkTable + '.' + @fkName;
    
    FETCH NEXT FROM fk_cursor INTO @fkName, @fkSchema, @fkTable;
END

CLOSE fk_cursor;
DEALLOCATE fk_cursor;
GO

-- Step 4: Drop primary key constraint
PRINT '';
PRINT 'Step 4: Dropping primary key constraint...';

DECLARE @pkName NVARCHAR(128);
SELECT @pkName = name
FROM sys.key_constraints
WHERE parent_object_id = OBJECT_ID('gk.BadgeRequest')
    AND type = 'PK';

IF @pkName IS NOT NULL
BEGIN
    EXEC('ALTER TABLE gk.BadgeRequest DROP CONSTRAINT [' + @pkName + ']');
    PRINT '  Dropped PK: ' + @pkName;
END
ELSE
BEGIN
    PRINT '  WARNING: Primary key constraint not found';
END
GO

-- Step 5: Create new RequestID column without IDENTITY
PRINT '';
PRINT 'Step 5: Creating new RequestID column without IDENTITY...';

-- Add new column as nullable first (required for non-empty table)
ALTER TABLE gk.BadgeRequest
ADD RequestID_New INT NULL;

PRINT '  Added RequestID_New column (nullable)';
GO

-- Step 6: Copy data from old column to new column
PRINT '';
PRINT 'Step 6: Copying data to new column...';

UPDATE gk.BadgeRequest
SET RequestID_New = RequestID;

DECLARE @rowsCopied INT = @@ROWCOUNT;
PRINT '  Copied ' + CAST(@rowsCopied AS VARCHAR) + ' rows';
GO

-- Step 6.5: Make RequestID_New NOT NULL
PRINT '';
PRINT 'Step 6.5: Making RequestID_New NOT NULL...';

-- First, ensure no NULLs exist
DECLARE @nullCount INT;
SELECT @nullCount = COUNT(*) FROM gk.BadgeRequest WHERE RequestID_New IS NULL;

IF @nullCount > 0
BEGIN
    PRINT '  ERROR: Found ' + CAST(@nullCount AS VARCHAR) + ' NULL values in RequestID_New';
    ROLLBACK TRANSACTION;
    PRINT '  Schema change FAILED - Transaction rolled back';
    RETURN;
END

-- Now make it NOT NULL
ALTER TABLE gk.BadgeRequest
ALTER COLUMN RequestID_New INT NOT NULL;

PRINT '  RequestID_New is now NOT NULL';
GO

-- Step 7: Drop old RequestID column
PRINT '';
PRINT 'Step 7: Dropping old RequestID column...';

ALTER TABLE gk.BadgeRequest
DROP COLUMN RequestID;

PRINT '  Dropped old RequestID column';
GO

-- Step 8: Rename new column to RequestID
PRINT '';
PRINT 'Step 8: Renaming RequestID_New to RequestID...';

EXEC sp_rename 'gk.BadgeRequest.RequestID_New', 'RequestID', 'COLUMN';

PRINT '  Renamed RequestID_New to RequestID';
GO

-- Step 9: Recreate primary key constraint
PRINT '';
PRINT 'Step 9: Recreating primary key constraint...';

ALTER TABLE gk.BadgeRequest
ADD CONSTRAINT PK_BadgeRequest_RequestID PRIMARY KEY CLUSTERED (RequestID);

PRINT '  Recreated primary key constraint';
GO

-- Step 10: Recreate foreign key constraints
PRINT '';
PRINT 'Step 10: Recreating foreign key constraints...';

-- BadgeRequest_Contractor
IF OBJECT_ID('gk.BadgeRequest_Contractor', 'U') IS NOT NULL
BEGIN
    ALTER TABLE gk.BadgeRequest_Contractor
    ADD CONSTRAINT FK_BadgeRequest_Contractor_BadgeRequest 
    FOREIGN KEY (RequestID) 
    REFERENCES gk.BadgeRequest(RequestID)
    ON DELETE CASCADE
    ON UPDATE NO ACTION;
    
    PRINT '  Recreated FK: BadgeRequest_Contractor';
END

-- BadgeRequest_Gate (if exists)
IF OBJECT_ID('gk.BadgeRequest_Gate', 'U') IS NOT NULL
BEGIN
    -- Check if FK already exists
    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE name = 'FK_BadgeRequest_Gate_BadgeRequest'
    )
    BEGIN
        ALTER TABLE gk.BadgeRequest_Gate
        ADD CONSTRAINT FK_BadgeRequest_Gate_BadgeRequest 
        FOREIGN KEY (RequestID) 
        REFERENCES gk.BadgeRequest(RequestID)
        ON DELETE CASCADE
        ON UPDATE NO ACTION;
        
        PRINT '  Recreated FK: BadgeRequest_Gate';
    END
END

-- BadgeRequest_History (if exists)
IF OBJECT_ID('gk.BadgeRequest_History', 'U') IS NOT NULL
BEGIN
    -- Check if FK already exists
    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE name = 'FK_BadgeRequest_History_BadgeRequest'
    )
    BEGIN
        ALTER TABLE gk.BadgeRequest_History
        ADD CONSTRAINT FK_BadgeRequest_History_BadgeRequest 
        FOREIGN KEY (RequestID) 
        REFERENCES gk.BadgeRequest(RequestID)
        ON DELETE CASCADE
        ON UPDATE NO ACTION;
        
        PRINT '  Recreated FK: BadgeRequest_History';
    END
END
GO

-- Step 11: Verify RequestID is no longer IDENTITY
PRINT '';
PRINT 'Step 11: Verifying RequestID is no longer IDENTITY...';

DECLARE @stillIdentity BIT;
SELECT @stillIdentity = is_identity
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'gk'
    AND t.name = 'BadgeRequest'
    AND c.name = 'RequestID';

IF @stillIdentity = 1
BEGIN
    PRINT '  ERROR: RequestID is still IDENTITY';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Schema change FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  Verification passed - RequestID is no longer IDENTITY';
END
GO

-- Step 12: Verify constraints
PRINT '';
PRINT 'Step 12: Verifying constraints...';

DECLARE @pkExists INT;
SELECT @pkExists = COUNT(*)
FROM sys.key_constraints
WHERE parent_object_id = OBJECT_ID('gk.BadgeRequest')
    AND type = 'PK';

IF @pkExists = 0
BEGIN
    PRINT '  ERROR: Primary key constraint not found';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Schema change FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  Primary key constraint verified';
END

DECLARE @fkCount INT;
SELECT @fkCount = COUNT(*)
FROM sys.foreign_keys fk
INNER JOIN sys.foreign_key_columns fc ON fk.object_id = fc.constraint_object_id
WHERE OBJECT_SCHEMA_NAME(fk.referenced_object_id) = 'gk'
    AND OBJECT_NAME(fk.referenced_object_id) = 'BadgeRequest'
    AND COL_NAME(fc.referenced_object_id, fc.referenced_column_id) = 'RequestID';

PRINT '  Foreign key constraints verified: ' + CAST(@fkCount AS VARCHAR);
GO

-- Step 13: Verify data integrity
PRINT '';
PRINT 'Step 13: Verifying data integrity...';

DECLARE @nullRequestIdCount INT;
SELECT @nullRequestIdCount = COUNT(*) FROM gk.BadgeRequest WHERE RequestID IS NULL;

IF @nullRequestIdCount > 0
BEGIN
    PRINT '  ERROR: Found ' + CAST(@nullRequestIdCount AS VARCHAR) + ' NULL RequestID values';
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Schema change FAILED - Transaction rolled back';
    RETURN;
END
ELSE
BEGIN
    PRINT '  Data integrity verified - no NULL RequestID values';
END
GO

-- Commit transaction
IF @@TRANCOUNT > 0
    COMMIT TRANSACTION;
GO

PRINT '';
PRINT '=== Schema Change Completed Successfully ===';
PRINT 'Completed at: ' + CONVERT(VARCHAR, GETDATE(), 120);
PRINT '';
PRINT 'RequestID is now a regular INT column (not IDENTITY)';
PRINT 'It can now accept Postgres-generated RequestID values directly';
PRINT '';
PRINT 'Next Steps:';
PRINT '1. Update sync engine code to use RequestID directly';
PRINT '2. Test sync in both directions';
PRINT '3. Verify data integrity';
GO

