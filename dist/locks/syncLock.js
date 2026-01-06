"use strict";
var __createBinding = (this && this.__createBinding) || (Object.create ? (function(o, m, k, k2) {
    if (k2 === undefined) k2 = k;
    var desc = Object.getOwnPropertyDescriptor(m, k);
    if (!desc || ("get" in desc ? !m.__esModule : desc.writable || desc.configurable)) {
      desc = { enumerable: true, get: function() { return m[k]; } };
    }
    Object.defineProperty(o, k2, desc);
}) : (function(o, m, k, k2) {
    if (k2 === undefined) k2 = k;
    o[k2] = m[k];
}));
var __setModuleDefault = (this && this.__setModuleDefault) || (Object.create ? (function(o, v) {
    Object.defineProperty(o, "default", { enumerable: true, value: v });
}) : function(o, v) {
    o["default"] = v;
});
var __importStar = (this && this.__importStar) || (function () {
    var ownKeys = function(o) {
        ownKeys = Object.getOwnPropertyNames || function (o) {
            var ar = [];
            for (var k in o) if (Object.prototype.hasOwnProperty.call(o, k)) ar[ar.length] = k;
            return ar;
        };
        return ownKeys(o);
    };
    return function (mod) {
        if (mod && mod.__esModule) return mod;
        var result = {};
        if (mod != null) for (var k = ownKeys(mod), i = 0; i < k.length; i++) if (k[i] !== "default") __createBinding(result, mod, k[i]);
        __setModuleDefault(result, mod);
        return result;
    };
})();
Object.defineProperty(exports, "__esModule", { value: true });
exports.acquireSyncLock = acquireSyncLock;
exports.releaseSyncLock = releaseSyncLock;
// src/locks/syncLock.ts
require("dotenv/config");
const db_1 = require("../db");
const os = __importStar(require("os"));
const LOCK_TTL_SECONDS = parseInt(process.env.LOCK_TTL_SECONDS ?? '900', 10);
function getLockIdentifier() {
    const hostname = os.hostname();
    const pid = process.pid;
    return `${hostname}-${pid}`;
}
async function ensureLockTable() {
    const pool = await (0, db_1.getPool)();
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
async function acquireSyncLock(lockName = 'GateKeeperSync') {
    const pool = await (0, db_1.getPool)();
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
    const transaction = new db_1.sql.Transaction(pool);
    try {
        await transaction.begin();
        // 1) Read existing lock row (use a fresh Request)
        const existingReq = new db_1.sql.Request(transaction);
        const existing = await existingReq
            .input('lockName', db_1.sql.NVarChar(100), lockName)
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
                const updateReq = new db_1.sql.Request(transaction);
                await updateReq
                    .input('lockName', db_1.sql.NVarChar(100), lockName)
                    .input('lockedUntil', db_1.sql.DateTime2, lockedUntil)
                    .input('lockedBy', db_1.sql.NVarChar(200), lockId)
                    .input('updatedAt', db_1.sql.DateTime2, now)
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
        const insertReq = new db_1.sql.Request(transaction);
        await insertReq
            .input('lockName', db_1.sql.NVarChar(100), lockName)
            .input('lockedUntil', db_1.sql.DateTime2, lockedUntil)
            .input('lockedBy', db_1.sql.NVarChar(200), lockId)
            .input('updatedAt', db_1.sql.DateTime2, now)
            .query(`
        INSERT INTO [${schema}].[AgentLock] (LockName, LockedUntil, LockedBy, UpdatedAt)
        VALUES (@lockName, @lockedUntil, @lockedBy, @updatedAt)
      `);
        await transaction.commit();
        return true;
    }
    catch (error) {
        try {
            await transaction.rollback();
        }
        catch {
            // ignore rollback errors
        }
        throw error;
    }
}
async function releaseSyncLock(lockName = 'GateKeeperSync') {
    const pool = await (0, db_1.getPool)();
    const schemaCheck = await pool.request().query(`
    SELECT SCHEMA_NAME 
    FROM INFORMATION_SCHEMA.SCHEMATA 
    WHERE SCHEMA_NAME = 'gk'
  `);
    const schema = schemaCheck.recordset.length > 0 ? 'gk' : 'dbo';
    const lockId = getLockIdentifier();
    try {
        await pool.request()
            .input('lockName', db_1.sql.NVarChar(100), lockName)
            .input('lockedBy', db_1.sql.NVarChar(200), lockId)
            .query(`
        UPDATE [${schema}].[AgentLock]
        SET LockedUntil = DATEADD(second, -1, SYSUTCDATETIME())
        WHERE LockName = @lockName 
          AND LockedBy = @lockedBy
      `);
    }
    catch (error) {
        console.error(`[${new Date().toISOString()}] Failed to release lock:`, error);
    }
}
