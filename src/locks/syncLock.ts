// src/locks/syncLock.ts
import 'dotenv/config';
import { getPool, sql } from '../db';
import * as os from 'os';

const LOCK_TTL_SECONDS = parseInt(process.env.LOCK_TTL_SECONDS ?? '900', 10);

function getLockIdentifier(): string {
  const hostname = os.hostname();
  const pid = process.pid;
  return `${hostname}-${pid}`;
}

async function ensureLockTable(): Promise<void> {
  const pool = await getPool();
  
  const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME 
    FROM INFORMATION_SCHEMA.SCHEMATA 
    WHERE SCHEMA_NAME = 'gk'
  `);
  
  const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';
  
  await pool.request().query(`
    IF NOT EXISTS (
      SELECT * FROM sys.objects 
      WHERE object_id = OBJECT_ID(N'[${schema}].[AgentLock]') 
      AND type in (N'U')
    )
    BEGIN
      CREATE TABLE [${schema}].[AgentLock] (
        LockName NVARCHAR(100) PRIMARY KEY,
        LockedUntil DATETIME2 NOT NULL,
        LockedBy NVARCHAR(200) NOT NULL,
        UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE()
      );
    END
  `);
}

export async function acquireSyncLock(lockName: string = 'GateKeeperSync'): Promise<boolean> {
  const pool = await getPool();
  await ensureLockTable();

  const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME
    FROM INFORMATION_SCHEMA.SCHEMATA
    WHERE SCHEMA_NAME = 'gk'
  `);
  const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';

  const lockId = getLockIdentifier();
  const now = new Date();
  const lockedUntil = new Date(now.getTime() + LOCK_TTL_SECONDS * 1000);

  const transaction = new sql.Transaction(pool);

  try {
    await transaction.begin();

    // 1) Read existing lock row (use a fresh Request)
    const existingReq = new sql.Request(transaction);
    const existing = await existingReq
      .input('lockName', sql.NVarChar(100), lockName)
      .query(`
        SELECT LockedUntil, LockedBy
        FROM [${schema}].[AgentLock]
        WHERE LockName = @lockName
      `);

    if (existing.recordset.length > 0) {
      const lock = existing.recordset[0];
      const lockedUntilDate = new Date(lock.LockedUntil);

      if (lockedUntilDate < now) {
        // 2) Expired -> update row (fresh Request; do NOT reuse existingReq)
        const updateReq = new sql.Request(transaction);
        await updateReq
          .input('lockName', sql.NVarChar(100), lockName)
          .input('lockedUntil', sql.DateTime2, lockedUntil)
          .input('lockedBy', sql.NVarChar(200), lockId)
          .input('updatedAt', sql.DateTime2, now)
          .query(`
            UPDATE [${schema}].[AgentLock]
            SET LockedUntil = @lockedUntil,
                LockedBy = @lockedBy,
                UpdatedAt = @updatedAt
            WHERE LockName = @lockName
          `);

        await transaction.commit();
        return true;
      }

      // Not expired -> lock is held
      await transaction.rollback();
      return false;
    }

    // 3) No existing row -> insert (fresh Request)
    const insertReq = new sql.Request(transaction);
    await insertReq
      .input('lockName', sql.NVarChar(100), lockName)
      .input('lockedUntil', sql.DateTime2, lockedUntil)
      .input('lockedBy', sql.NVarChar(200), lockId)
      .input('updatedAt', sql.DateTime2, now)
      .query(`
        INSERT INTO [${schema}].[AgentLock] (LockName, LockedUntil, LockedBy, UpdatedAt)
        VALUES (@lockName, @lockedUntil, @lockedBy, @updatedAt)
      `);

    await transaction.commit();
    return true;
  } catch (error) {
    try {
      await transaction.rollback();
    } catch {
      // ignore rollback errors
    }
    throw error;
  }
}

export async function releaseSyncLock(lockName: string = 'GateKeeperSync'): Promise<void> {
  const pool = await getPool();
  
  const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME 
    FROM INFORMATION_SCHEMA.SCHEMATA 
    WHERE SCHEMA_NAME = 'gk'
  `);
  const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';
  
  const lockId = getLockIdentifier();
  
  try {
    await pool.request()
      .input('lockName', sql.NVarChar(100), lockName)
      .input('lockedBy', sql.NVarChar(200), lockId)
      .query(`
        UPDATE [${schema}].[AgentLock]
        SET LockedUntil = DATEADD(second, -1, SYSUTCDATETIME())
        WHERE LockName = @lockName 
          AND LockedBy = @lockedBy
      `);
  } catch (error) {
    console.error(`[${new Date().toISOString()}] Failed to release lock:`, error);
  }
}

