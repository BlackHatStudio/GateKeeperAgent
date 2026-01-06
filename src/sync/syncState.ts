// src/sync/syncState.ts
import { getPool, sql } from '../db';

export interface SyncStateRecord {
  TableName: string;
  Direction: 'SqlToPg' | 'PgToSql';
  LastSuccessUtc: Date;
  LastSqlVersion?: string;
  LastPgUpdatedAt?: Date;
}

/**
 * Ensures the SyncState table exists in SQL Server.
 */
async function ensureSyncStateTable(): Promise<void> {
  const pool = await getPool();
  
  const schemaCheckResult = await pool.request().query(`
    SELECT SCHEMA_NAME
    FROM INFORMATION_SCHEMA.SCHEMATA
    WHERE SCHEMA_NAME = 'gk'
  `);
  const currentSchema = schemaCheckResult.recordset.length > 0 ? 'gk' : 'dbo';

  await pool.request().query(`
    IF NOT EXISTS (
      SELECT * FROM sys.objects 
      WHERE object_id = OBJECT_ID(N'[${currentSchema}].[SyncState]') 
      AND type in (N'U')
    )
    BEGIN
      CREATE TABLE [${currentSchema}].[SyncState] (
        TableName NVARCHAR(200) NOT NULL,
        Direction NVARCHAR(20) NOT NULL,
        LastSuccessUtc DATETIME2 NOT NULL,
        LastSqlVersion NVARCHAR(100) NULL,
        LastPgUpdatedAt DATETIME2 NULL,
        UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        PRIMARY KEY (TableName, Direction)
      );
    END
  `);
}

/**
 * Gets the last successful sync timestamp for a table and direction.
 */
export async function getLastSyncState(
  tableName: string,
  direction: 'SqlToPg' | 'PgToSql'
): Promise<SyncStateRecord | null> {
  const pool = await getPool();
  await ensureSyncStateTable();

  const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME
    FROM INFORMATION_SCHEMA.SCHEMATA
    WHERE SCHEMA_NAME = 'gk'
  `);
  const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';

  const result = await pool.request()
    .input('tableName', sql.NVarChar(200), tableName)
    .input('direction', sql.NVarChar(20), direction)
    .query(`
      SELECT TableName, Direction, LastSuccessUtc, LastSqlVersion, LastPgUpdatedAt
      FROM [${schema}].[SyncState]
      WHERE TableName = @tableName AND Direction = @direction
    `);

  if (result.recordset.length === 0) {
    return null;
  }

  const row = result.recordset[0];
  return {
    TableName: row.TableName,
    Direction: row.Direction,
    LastSuccessUtc: new Date(row.LastSuccessUtc),
    LastSqlVersion: row.LastSqlVersion || undefined,
    LastPgUpdatedAt: row.LastPgUpdatedAt ? new Date(row.LastPgUpdatedAt) : undefined,
  };
}

/**
 * Updates the sync state after a successful sync.
 */
export async function updateSyncState(
  tableName: string,
  direction: 'SqlToPg' | 'PgToSql',
  lastSqlVersion?: string,
  lastPgUpdatedAt?: Date
): Promise<void> {
  const pool = await getPool();
  await ensureSyncStateTable();

  const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME
    FROM INFORMATION_SCHEMA.SCHEMATA
    WHERE SCHEMA_NAME = 'gk'
  `);
  const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';

  const now = new Date();

  await pool.request()
    .input('tableName', sql.NVarChar(200), tableName)
    .input('direction', sql.NVarChar(20), direction)
    .input('lastSuccessUtc', sql.DateTime2, now)
    .input('lastSqlVersion', sql.NVarChar(100), lastSqlVersion || null)
    .input('lastPgUpdatedAt', sql.DateTime2, lastPgUpdatedAt || null)
    .query(`
      MERGE [${schema}].[SyncState] AS target
      USING (SELECT @tableName AS TableName, @direction AS Direction) AS source
      ON target.TableName = source.TableName AND target.Direction = source.Direction
      WHEN MATCHED THEN
        UPDATE SET
          LastSuccessUtc = @lastSuccessUtc,
          LastSqlVersion = @lastSqlVersion,
          LastPgUpdatedAt = @lastPgUpdatedAt,
          UpdatedAt = GETDATE()
      WHEN NOT MATCHED THEN
        INSERT (TableName, Direction, LastSuccessUtc, LastSqlVersion, LastPgUpdatedAt)
        VALUES (@tableName, @direction, @lastSuccessUtc, @lastSqlVersion, @lastPgUpdatedAt);
    `);
}

