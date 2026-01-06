-- Migration Script: Rename BadgeRequest columns to make portal_request_id the primary RequestID
-- This script:
-- 1. Renames RequestID to RequestID_old (preserves old IDENTITY column)
-- 2. Renames portal_request_id to RequestID (becomes new primary key)
-- 3. Moves RequestID to first column position by recreating table
-- 
-- IMPORTANT: 
-- 1. Backup database before running this script
-- 2. Run this script during maintenance window
-- 3. Verify data integrity after migration
-- 4. Test on non-production environment first

USE [GateKeeperV2];
GO

SET NOCOUNT ON;
GO

PRINT '=== Rename BadgeRequest Columns ===';
PRINT 'Started at: ' + CONVERT(VARCHAR, GETDATE(), 120);
GO

BEGIN TRANSACTION;
GO

-- Step 1: Verify current state
PRINT '';
PRINT 'Step 1: Verifying current state...';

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

-- Step 2: Drop foreign key constraints that reference RequestID
PRINT '';
PRINT 'Step 2: Dropping foreign key constraints...';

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

-- Step 3: Drop primary key constraint
PRINT '';
PRINT 'Step 3: Dropping primary key constraint...';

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

-- Step 4: Rename RequestID to RequestID_old
PRINT '';
PRINT 'Step 4: Renaming RequestID to RequestID_old...';

-- Check if RequestID_old already exists
IF EXISTS (
    SELECT 1 FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'gk' AND t.name = 'BadgeRequest' AND c.name = 'RequestID_old'
)
BEGIN
    PRINT '  RequestID_old already exists - dropping it first';
    ALTER TABLE gk.BadgeRequest DROP COLUMN RequestID_old;
END

EXEC sp_rename 'gk.BadgeRequest.RequestID', 'RequestID_old', 'COLUMN';

PRINT '  Renamed RequestID to RequestID_old';
GO

-- Step 5: Rename portal_request_id to RequestID
PRINT '';
PRINT 'Step 5: Renaming portal_request_id to RequestID...';

EXEC sp_rename 'gk.BadgeRequest.portal_request_id', 'RequestID', 'COLUMN';

PRINT '  Renamed portal_request_id to RequestID';
GO

-- Step 6: Make RequestID NOT NULL (if it isn't already)
PRINT '';
PRINT 'Step 6: Ensuring RequestID is NOT NULL...';

DECLARE @isNullable VARCHAR(3);
SELECT @isNullable = is_nullable
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'gk'
    AND TABLE_NAME = 'BadgeRequest'
    AND COLUMN_NAME = 'RequestID';

IF @isNullable = 'YES'
BEGIN
    DECLARE @nullCount INT;
    SELECT @nullCount = COUNT(*) FROM gk.BadgeRequest WHERE RequestID IS NULL;
    
    IF @nullCount > 0
    BEGIN
        PRINT '  ERROR: Found ' + CAST(@nullCount AS VARCHAR) + ' NULL values in RequestID';
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        PRINT '  Migration FAILED - Transaction rolled back';
        RETURN;
    END
    
    ALTER TABLE gk.BadgeRequest
    ALTER COLUMN RequestID INT NOT NULL;
    
    PRINT '  RequestID is now NOT NULL';
END
ELSE
BEGIN
    PRINT '  RequestID is already NOT NULL';
END
GO

-- Step 7: Recreate primary key constraint on new RequestID
PRINT '';
PRINT 'Step 7: Recreating primary key constraint on RequestID...';

ALTER TABLE gk.BadgeRequest
ADD CONSTRAINT PK_BadgeRequest_RequestID PRIMARY KEY CLUSTERED (RequestID);

PRINT '  Recreated primary key constraint';
GO

-- Step 8: Update dependent tables to use new RequestID
PRINT '';
PRINT 'Step 8: Updating BadgeRequest_Contractor.RequestID...';

UPDATE brc
SET brc.RequestID = br.RequestID
FROM gk.BadgeRequest_Contractor brc
INNER JOIN gk.BadgeRequest br ON brc.RequestID = br.RequestID_old
WHERE br.RequestID IS NOT NULL;

DECLARE @contractorUpdated INT = @@ROWCOUNT;
PRINT '  Updated BadgeRequest_Contractor records: ' + CAST(@contractorUpdated AS VARCHAR);
GO

-- Step 9: Update BadgeRequest_Gate if it exists
PRINT '';
PRINT 'Step 9: Updating BadgeRequest_Gate.RequestID...';

IF OBJECT_ID('gk.BadgeRequest_Gate', 'U') IS NOT NULL
BEGIN
    UPDATE brg
    SET brg.RequestID = br.RequestID
    FROM gk.BadgeRequest_Gate brg
    INNER JOIN gk.BadgeRequest br ON brg.RequestID = br.RequestID_old
    WHERE br.RequestID IS NOT NULL;
    
    DECLARE @gateUpdated INT = @@ROWCOUNT;
    PRINT '  Updated BadgeRequest_Gate records: ' + CAST(@gateUpdated AS VARCHAR);
END
ELSE
BEGIN
    PRINT '  BadgeRequest_Gate table not found - skipping';
END
GO

-- Step 10: Update BadgeRequest_History if it exists
PRINT '';
PRINT 'Step 10: Updating BadgeRequest_History.RequestID...';

IF OBJECT_ID('gk.BadgeRequest_History', 'U') IS NOT NULL
BEGIN
    UPDATE brh
    SET brh.RequestID = br.RequestID
    FROM gk.BadgeRequest_History brh
    INNER JOIN gk.BadgeRequest br ON brh.RequestID = br.RequestID_old
    WHERE br.RequestID IS NOT NULL;
    
    DECLARE @historyUpdated INT = @@ROWCOUNT;
    PRINT '  Updated BadgeRequest_History records: ' + CAST(@historyUpdated AS VARCHAR);
END
ELSE
BEGIN
    PRINT '  BadgeRequest_History table not found - skipping';
END
GO

-- Step 11: Recreate table with RequestID as first column
-- Note: Foreign keys will be recreated after table recreation
PRINT '';
PRINT 'Step 12: Recreating table with RequestID as first column...';

-- Build column definitions using FOR XML PATH for proper concatenation
DECLARE @createSQL NVARCHAR(MAX);
DECLARE @columnDefs NVARCHAR(MAX);

-- Start with RequestID and RequestID_old
SET @createSQL = 'CREATE TABLE gk.BadgeRequest_New ([RequestID] INT NOT NULL,[RequestID_old] INT NOT NULL';

-- Build all other column definitions
SELECT @columnDefs = STUFF((
    SELECT ',' + 
        '[' + COLUMN_NAME + '] ' + 
        DATA_TYPE + 
        CASE 
            -- Only add length/precision for types that support it
            WHEN DATA_TYPE IN ('varchar', 'nvarchar', 'char', 'nchar', 'varbinary', 'binary')
                AND CHARACTER_MAXIMUM_LENGTH IS NOT NULL 
                AND CHARACTER_MAXIMUM_LENGTH = -1 THEN '(MAX)'
            WHEN DATA_TYPE IN ('varchar', 'nvarchar', 'char', 'nchar', 'varbinary', 'binary')
                AND CHARACTER_MAXIMUM_LENGTH IS NOT NULL 
                THEN '(' + CAST(CHARACTER_MAXIMUM_LENGTH AS VARCHAR) + ')'
            WHEN DATA_TYPE IN ('decimal', 'numeric')
                AND NUMERIC_PRECISION IS NOT NULL 
                THEN '(' + CAST(NUMERIC_PRECISION AS VARCHAR) + 
                     CASE WHEN NUMERIC_SCALE IS NOT NULL AND NUMERIC_SCALE > 0 
                         THEN ',' + CAST(NUMERIC_SCALE AS VARCHAR) 
                         ELSE '' 
                     END + ')'
            WHEN DATA_TYPE IN ('float', 'real')
                AND NUMERIC_PRECISION IS NOT NULL 
                THEN '(' + CAST(NUMERIC_PRECISION AS VARCHAR) + ')'
            -- For int, bigint, smallint, tinyint, bit, date, datetime2, etc. - no length/precision
            ELSE '' 
        END +
        CASE WHEN IS_NULLABLE = 'NO' THEN ' NOT NULL' ELSE ' NULL' END
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'gk' 
        AND TABLE_NAME = 'BadgeRequest'
        AND COLUMN_NAME NOT IN ('RequestID', 'RequestID_old')
    ORDER BY ORDINAL_POSITION
    FOR XML PATH(''), TYPE
).value('.', 'NVARCHAR(MAX)'), 1, 1, '');

-- Combine and close the CREATE TABLE statement
IF @columnDefs IS NOT NULL
    SET @createSQL = @createSQL + ',' + @columnDefs;
SET @createSQL = @createSQL + ')';

-- Execute CREATE TABLE
BEGIN TRY
    EXEC sp_executesql @createSQL;
    PRINT '  Created new table structure';
END TRY
BEGIN CATCH
    PRINT '  ERROR creating table: ' + ERROR_MESSAGE();
    PRINT '  SQL Statement: ' + @createSQL;
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Migration FAILED - Transaction rolled back';
    RETURN;
END CATCH

-- Copy data - build column lists using STUFF with FOR XML PATH
DECLARE @insertCols NVARCHAR(MAX) = '[RequestID],[RequestID_old]';
DECLARE @selectCols NVARCHAR(MAX) = '[RequestID],[RequestID_old]';

-- Build additional columns
DECLARE @otherCols NVARCHAR(MAX);
SELECT @otherCols = STUFF((
    SELECT ',' + '[' + COLUMN_NAME + ']'
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'gk' 
        AND TABLE_NAME = 'BadgeRequest'
        AND COLUMN_NAME NOT IN ('RequestID', 'RequestID_old')
    ORDER BY ORDINAL_POSITION
    FOR XML PATH(''), TYPE
).value('.', 'NVARCHAR(MAX)'), 1, 1, '');

SET @insertCols = @insertCols + ',' + @otherCols;
SET @selectCols = @selectCols + ',' + @otherCols;

-- Execute INSERT
BEGIN TRY
    DECLARE @insertSQL NVARCHAR(MAX) = 'INSERT INTO gk.BadgeRequest_New (' + @insertCols + ') SELECT ' + @selectCols + ' FROM gk.BadgeRequest';
    EXEC sp_executesql @insertSQL;
    
    DECLARE @rowsCopied INT = @@ROWCOUNT;
    PRINT '  Copied ' + CAST(@rowsCopied AS VARCHAR) + ' rows to new table';
END TRY
BEGIN CATCH
    PRINT '  ERROR copying data: ' + ERROR_MESSAGE();
    PRINT '  INSERT Statement: ' + @insertSQL;
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT '  Migration FAILED - Transaction rolled back';
    RETURN;
END CATCH

-- Drop old table
DROP TABLE gk.BadgeRequest;

-- Rename new table
EXEC sp_rename 'gk.BadgeRequest_New', 'BadgeRequest';

PRINT '  Table recreated with RequestID as first column';

-- Recreate primary key constraint on new table
ALTER TABLE gk.BadgeRequest
ADD CONSTRAINT PK_BadgeRequest_RequestID PRIMARY KEY CLUSTERED (RequestID);

PRINT '  Recreated primary key constraint on new table';
GO

-- Step 12: Recreate foreign key constraints on new table
PRINT '';
PRINT 'Step 12: Recreating foreign key constraints on new table...';

IF OBJECT_ID('gk.BadgeRequest_Contractor', 'U') IS NOT NULL
BEGIN
    -- Drop FK if it exists
    IF EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE name = 'FK_BadgeRequest_Contractor_BadgeRequest'
    )
    BEGIN
        ALTER TABLE gk.BadgeRequest_Contractor DROP CONSTRAINT FK_BadgeRequest_Contractor_BadgeRequest;
    END
    
    ALTER TABLE gk.BadgeRequest_Contractor
    ADD CONSTRAINT FK_BadgeRequest_Contractor_BadgeRequest 
    FOREIGN KEY (RequestID) 
    REFERENCES gk.BadgeRequest(RequestID)
    ON DELETE CASCADE
    ON UPDATE NO ACTION;
    
    PRINT '  Recreated FK: BadgeRequest_Contractor';
END

IF OBJECT_ID('gk.BadgeRequest_Gate', 'U') IS NOT NULL
BEGIN
    IF EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE name = 'FK_BadgeRequest_Gate_BadgeRequest'
    )
    BEGIN
        ALTER TABLE gk.BadgeRequest_Gate DROP CONSTRAINT FK_BadgeRequest_Gate_BadgeRequest;
    END
    
    ALTER TABLE gk.BadgeRequest_Gate
    ADD CONSTRAINT FK_BadgeRequest_Gate_BadgeRequest 
    FOREIGN KEY (RequestID) 
    REFERENCES gk.BadgeRequest(RequestID)
    ON DELETE CASCADE
    ON UPDATE NO ACTION;
    
    PRINT '  Recreated FK: BadgeRequest_Gate';
END

IF OBJECT_ID('gk.BadgeRequest_History', 'U') IS NOT NULL
BEGIN
    IF EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE name = 'FK_BadgeRequest_History_BadgeRequest'
    )
    BEGIN
        ALTER TABLE gk.BadgeRequest_History DROP CONSTRAINT FK_BadgeRequest_History_BadgeRequest;
    END
    
    ALTER TABLE gk.BadgeRequest_History
    ADD CONSTRAINT FK_BadgeRequest_History_BadgeRequest 
    FOREIGN KEY (RequestID) 
    REFERENCES gk.BadgeRequest(RequestID)
    ON DELETE CASCADE
    ON UPDATE NO ACTION;
    
    PRINT '  Recreated FK: BadgeRequest_History';
END
GO

-- Step 13: Verify migration
PRINT '';
PRINT 'Step 13: Verifying migration...';

-- Check RequestID is first column
DECLARE @firstCol NVARCHAR(128);
SELECT @firstCol = COLUMN_NAME
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'gk' AND TABLE_NAME = 'BadgeRequest'
ORDER BY ORDINAL_POSITION;

IF @firstCol != 'RequestID'
BEGIN
    PRINT '  WARNING: RequestID is not the first column (found: ' + @firstCol + ')';
END
ELSE
BEGIN
    PRINT '  RequestID is the first column - verified';
END

-- Check RequestID_old exists
IF EXISTS (
    SELECT 1 FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'gk' AND t.name = 'BadgeRequest' AND c.name = 'RequestID_old'
)
BEGIN
    PRINT '  RequestID_old column exists - verified';
END
ELSE
BEGIN
    PRINT '  WARNING: RequestID_old column not found';
END

-- Verify referential integrity
DECLARE @fkViolations INT;
SELECT @fkViolations = COUNT(*)
FROM gk.BadgeRequest_Contractor brc
LEFT JOIN gk.BadgeRequest br ON brc.RequestID = br.RequestID
WHERE br.RequestID IS NULL;

IF @fkViolations > 0
BEGIN
    PRINT '  ERROR: ' + CAST(@fkViolations AS VARCHAR) + ' FK violations found';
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
PRINT 'Changes made:';
PRINT '  1. RequestID renamed to RequestID_old';
PRINT '  2. portal_request_id renamed to RequestID';
PRINT '  3. RequestID moved to first column position';
PRINT '  4. Primary key recreated on new RequestID';
PRINT '  5. Foreign keys recreated';
PRINT '';
PRINT 'Next Steps:';
PRINT '1. Verify data integrity manually';
PRINT '2. Update sync engine code (already done)';
PRINT '3. Test sync in both directions';
GO
