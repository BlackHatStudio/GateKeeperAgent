"use strict";
Object.defineProperty(exports, "__esModule", { value: true });
exports.runSync = runSync;
// src/sync/syncEngine.ts
const db_1 = require("../db");
const pg_1 = require("../pg");
const syncPlan_1 = require("./syncPlan");
const syncState_1 = require("./syncState");
/**
 * Syncs a one-way table (SQL Server -> Postgres only).
 */
async function syncOneWayTable(mapping, metrics) {
    const sqlPool = await (0, db_1.getPool)();
    const pgPool = (0, pg_1.getPgPool)();
    // NOTE: Do NOT call pgPool.connect() - pgPool.query() handles connections internally
    const startTime = Date.now();
    // Use SQL table name for sync state tracking
    const state = await (0, syncState_1.getLastSyncState)(mapping.sqlTable, 'SqlToPg');
    const lastSync = state?.LastSuccessUtc;
    // Check if SQL Server table has UpdatedAt column
    const updatedAtSqlCol = mapping.updatedAtSql || 'UpdatedAt';
    const hasUpdatedAt = await checkHasUpdatedAtColumn(sqlPool, mapping.sqlSchema, mapping.sqlTable, updatedAtSqlCol);
    metrics.hasUpdatedAt = hasUpdatedAt;
    let sqlResult;
    if (hasUpdatedAt && lastSync) {
        // Incremental sync
        sqlResult = await sqlPool.request()
            .input('lastSync', db_1.sql.DateTime2, lastSync)
            .query(`
        SELECT *
        FROM [${mapping.sqlSchema}].[${mapping.sqlTable}]
        WHERE [${updatedAtSqlCol}] > @lastSync
        ORDER BY [${updatedAtSqlCol}]
      `);
    }
    else {
        // Full scan (no UpdatedAt or first sync)
        if (!hasUpdatedAt && lastSync) {
            console.warn(`⚠️  Table ${mapping.sqlSchema}.${mapping.sqlTable} lacks UpdatedAt column; performing full scan`);
        }
        sqlResult = await sqlPool.request()
            .query(`SELECT * FROM [${mapping.sqlSchema}].[${mapping.sqlTable}]`);
    }
    metrics.fetchedSql = sqlResult.recordset.length;
    if (sqlResult.recordset.length === 0) {
        metrics.durationMs = Date.now() - startTime;
        return;
    }
    // Build column mapping: SQL column -> PG column
    const columnMap = mapping.columnMap || {};
    // Use keys from columnMap as the source of truth for which columns to sync
    // If columnMap is defined, use only its keys (SQL columns); otherwise use all SQL columns
    const sqlColumns = columnMap && Object.keys(columnMap).length > 0
        ? Object.keys(columnMap) // Use columnMap keys as the definitive list
        : Object.keys(sqlResult.recordset[0]); // Fallback to all SQL columns if no mapping
    // Get PG column names (mapped values from columnMap) - these are the target columns
    let pgColumns = sqlColumns.map(sqlCol => {
        if (columnMap && columnMap[sqlCol]) {
            return columnMap[sqlCol]; // Use mapped PG column name
        }
        return sqlCol; // Fallback to SQL name if no mapping
    });
    // Facility-specific: add code column (derived, not mapped)
    if (mapping.sqlTable === 'Facility' && mapping.pgTable === 'facility') {
        if (!pgColumns.includes('code')) {
            pgColumns = ['id', 'code', ...pgColumns.filter(c => c !== 'id')];
        }
    }
    // Approver-specific: add external_id column (derived, not mapped)
    if (mapping.sqlTable === 'Approver' && mapping.pgTable === 'approver') {
        if (!pgColumns.includes('external_id')) {
            // Ensure id is first, then external_id, then rest
            pgColumns = ['id', 'external_id', ...pgColumns.filter(c => c !== 'id' && c !== 'external_id')];
        }
    }
    // Build upsert query for Postgres with proper quoting
    // Quote table name if it's mixed-case (contains uppercase or underscore)
    const needsQuoting = mapping.pgTable !== mapping.pgTable.toLowerCase();
    const pgTableRef = needsQuoting ? `"${mapping.pgTable}"` : mapping.pgTable;
    const pgSchemaRef = `"${mapping.pgSchema}"`; // Always quote schema for consistency
    // Get primary key column (use mapping if available)
    let pkPg;
    if (mapping.pkPg) {
        pkPg = mapping.pkPg;
    }
    else {
        // Detect primary key column (try common names)
        const pkSql = mapping.pkSql || sqlColumns.find(col => col.toLowerCase() === 'id' ||
            col === 'Id' ||
            col === 'ID' ||
            col.toLowerCase().endsWith('id')) || sqlColumns[0];
        // Map SQL PK to PG PK using columnMap
        pkPg = (columnMap && columnMap[pkSql]) ? columnMap[pkSql] : pkSql;
    }
    // Build PG column list with proper quoting
    const pgColumnsQuoted = pgColumns.map(col => `"${col}"`).join(', ');
    const pgValues = pgColumns.map((_, i) => `$${i + 1}`).join(', ');
    const pgConflict = pgColumns.map(col => `"${col}" = EXCLUDED."${col}"`).join(', ');
    // Upsert each row: map -> transform -> validate FK -> upsert
    let upserted = 0;
    let transformsApplied = 0;
    let companyIdZeroToNullCount = 0;
    let sampleContractorId = null;
    const valueTransforms = mapping.valueTransforms || {};
    const debugTransforms = process.env.DEBUG_TRANSFORMS === '1';
    for (const row of sqlResult.recordset) {
        // Build case-insensitive lookup for SQL row keys
        const sourceKeyByLower = {};
        for (const k of Object.keys(row)) {
            sourceKeyByLower[k.toLowerCase()] = k;
        }
        // 1) Map SQL row to target-column keyed object
        const mapped = {};
        for (const [srcCol, tgtCol] of Object.entries(columnMap)) {
            // Find actual source key (case-insensitive)
            const actualSrcKey = sourceKeyByLower[srcCol.toLowerCase()] || srcCol;
            mapped[tgtCol] = row[actualSrcKey];
        }
        // 1.5) Facility-specific: derive code from id if missing
        if (mapping.sqlTable === 'Facility' && mapping.pgTable === 'facility') {
            if (mapped.id != null && (mapped.code == null || mapped.code === '')) {
                mapped.code = String(mapped.id);
            }
        }
        // 1.6) Approver-specific: derive external_id from id (ApproverID) for traceability
        if (mapping.sqlTable === 'Approver' && mapping.pgTable === 'approver') {
            if (mapped.id != null && mapped.external_id == null) {
                mapped.external_id = String(mapped.id);
            }
        }
        // 2) Apply transforms on target columns (using case-insensitive source lookup)
        let transformCountForRow = 0;
        if (mapping.valueTransforms) {
            for (const transformKey of Object.keys(mapping.valueTransforms)) {
                // Resolve actual source key using case-insensitive lookup
                const actualSourceKey = sourceKeyByLower[transformKey.toLowerCase()];
                if (!actualSourceKey) {
                    // Debug log for case mismatch diagnosis
                    if (debugTransforms) {
                        console.log(`[DEBUG_TRANSFORMS] Transform key "${transformKey}" not found in row keys ` +
                            `(case mismatch?). Available keys: ${Object.keys(row).join(', ')}`);
                    }
                    continue; // Skip transform if source key not found
                }
                // Guard: Ensure source column exists in columnMap
                if (!columnMap[transformKey]) {
                    throw new Error(`Transform error in ${mapping.sqlSchema}.${mapping.sqlTable}: ` +
                        `valueTransforms key "${transformKey}" not found in columnMap. ` +
                        `Available columns: ${Object.keys(columnMap).join(', ')}`);
                }
                // Get target column from columnMap
                const tgtCol = columnMap[transformKey];
                // Guard: Ensure target column exists in mapped row
                if (!(tgtCol in mapped)) {
                    throw new Error(`Transform error in ${mapping.sqlSchema}.${mapping.sqlTable}: ` +
                        `target column "${tgtCol}" (mapped from source "${transformKey}") not found in mapped row. ` +
                        `Available mapped columns: ${Object.keys(mapped).join(', ')}`);
                }
                // Use sqlRow[actualSourceKey] for transform decision, apply result to mapped target column
                const sourceValue = row[actualSourceKey];
                const fn = mapping.valueTransforms[transformKey];
                const before = mapped[tgtCol];
                const after = fn(sourceValue);
                // Track companyID 0 -> null transforms and log sample contractorid
                if (transformKey.toLowerCase() === 'companyid' && sourceValue === 0 && after === null) {
                    companyIdZeroToNullCount++;
                    // Capture first sample contractorid
                    if (sampleContractorId === null) {
                        const pkSqlCol = mapping.pkSql || 'ContractorID';
                        const actualPkKey = sourceKeyByLower[pkSqlCol.toLowerCase()] || pkSqlCol;
                        sampleContractorId = row[actualPkKey];
                    }
                }
                if (after !== before) {
                    transformCountForRow++;
                }
                mapped[tgtCol] = after;
            }
            transformsApplied += transformCountForRow;
        }
        // 3) FK validation should use `mapped` (transformed) values
        let fkOk = true;
        if (mapping.sqlTable === 'Contractor' && mapping.pgTable === 'contractor') {
            fkOk = await validateRowFk(mapped, pgPool, 'companyid', // PG FK column name (mapped)
            'public', // FK target schema
            'company', // FK target table
            'companyID', // FK target column (PG) - from Company table mapping
            row[mapping.pkSql || 'ContractorID'], // PK value for logging
            mapping.pkSql || 'ContractorID', // PK column name for logging
            metrics);
        }
        if (!fkOk) {
            continue; // Skip this row
        }
        // 4) Build values[] from mapped (in pgColumns order)
        const values = pgColumns.map((col) => mapped[col]);
        try {
            await pgPool.query(`
        INSERT INTO ${pgSchemaRef}.${pgTableRef} (${pgColumnsQuoted})
        VALUES (${pgValues})
        ON CONFLICT ("${pkPg}") DO UPDATE SET ${pgConflict}
      `, values);
            upserted++;
        }
        catch (error) {
            console.error(`❌ Failed to upsert row in ${pgSchemaRef}.${pgTableRef}:`, error.message);
            throw error;
        }
    }
    metrics.upsertedPg = upserted;
    metrics.valueTransformsApplied = transformsApplied;
    metrics.durationMs = Date.now() - startTime;
    if (transformsApplied > 0) {
        console.log(`ℹ️  Applied value transforms to ${transformsApplied} value(s) in ${mapping.sqlSchema}.${mapping.sqlTable}`);
    }
    // Debug logging for companyID 0 -> null transforms
    if (debugTransforms && companyIdZeroToNullCount > 0) {
        console.log(`[DEBUG_TRANSFORMS] ${mapping.sqlSchema}.${mapping.sqlTable}: ` +
            `Applied companyID 0 -> null transform to ${companyIdZeroToNullCount} row(s)` +
            (sampleContractorId !== null ? ` (sample contractorid: ${sampleContractorId})` : ''));
    }
    // Update sync state using SQL table name
    await (0, syncState_1.updateSyncState)(mapping.sqlTable, 'SqlToPg');
}
/**
 * Validates a single row's foreign key reference using transformed values.
 * Returns true if FK is valid (null is allowed for nullable FKs), false otherwise.
 */
async function validateRowFk(mapped, // Mapped row with target column names (already transformed)
pgPool, fkPgColumn, // PG FK column name (e.g., "companyid")
fkTargetSchema, // FK target schema (e.g., "public")
fkTargetTable, // FK target table (e.g., "company")
fkTargetColumn, // FK target column (e.g., "companyID")
pkValue, // PK value for logging
pkColumn, // PK column name for logging
metrics) {
    const fkValue = mapped[fkPgColumn];
    // Null is allowed for nullable FK columns (after transform, 0 becomes null)
    if (fkValue == null) {
        return true; // Null FK is valid
    }
    // If FK is 0 (should have been transformed to null, but check anyway)
    if (fkValue === 0) {
        metrics.skippedInvalidFk++;
        console.warn(`⚠️  Skipping ${pkColumn}=${pkValue}: ${fkPgColumn} is 0 (should be transformed to null)`);
        return false;
    }
    // Query PG to check if FK value exists
    const fkTargetTableRef = fkTargetTable !== fkTargetTable.toLowerCase()
        ? `"${fkTargetTable}"`
        : fkTargetTable;
    const fkTargetSchemaRef = `"${fkTargetSchema}"`;
    const fkTargetColumnRef = `"${fkTargetColumn}"`;
    const validFkResult = await pgPool.query(`
    SELECT ${fkTargetColumnRef}
    FROM ${fkTargetSchemaRef}.${fkTargetTableRef}
    WHERE ${fkTargetColumnRef} = $1
    LIMIT 1
  `, [fkValue]);
    if (validFkResult.rows.length === 0) {
        metrics.skippedInvalidFk++;
        console.warn(`⚠️  Skipping ${pkColumn}=${pkValue}: ${fkPgColumn}=${fkValue} (not found in ${fkTargetSchema}.${fkTargetTable})`);
        return false;
    }
    return true;
}
/**
 * Syncs a bidirectional table (SQL Server <-> Postgres).
 * Conflict resolution: newer UpdatedAt wins; if tie, prefer SQL Server.
 */
async function syncBidirectionalTable(mapping, metrics) {
    const sqlPool = await (0, db_1.getPool)();
    const pgPool = (0, pg_1.getPgPool)();
    // NOTE: Do NOT call pgPool.connect() - pgPool.query() handles connections internally
    const startTime = Date.now();
    // Use SQL table name for sync state tracking
    const sqlState = await (0, syncState_1.getLastSyncState)(mapping.sqlTable, 'SqlToPg');
    const pgState = await (0, syncState_1.getLastSyncState)(mapping.sqlTable, 'PgToSql');
    const lastSqlSync = sqlState?.LastSuccessUtc;
    const lastPgSync = pgState?.LastSuccessUtc;
    // #region agent log
    fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:359', message: 'Sync state watermarks', data: { table: mapping.sqlTable, lastSqlSync: lastSqlSync?.toISOString() || null, lastPgSync: lastPgSync?.toISOString() || null }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'A' }) }).catch(() => { });
    // #endregion
    // Check if SQL Server table has UpdatedAt column
    const updatedAtSqlCol = mapping.updatedAtSql || 'UpdatedAt';
    const hasUpdatedAt = await checkHasUpdatedAtColumn(sqlPool, mapping.sqlSchema, mapping.sqlTable, updatedAtSqlCol);
    metrics.hasUpdatedAt = hasUpdatedAt;
    // Build column mapping: SQL column -> PG column
    const columnMap = mapping.columnMap || {};
    const sqlToPgColumn = (sqlCol) => {
        return columnMap[sqlCol] || sqlCol; // Use mapping if available, otherwise use SQL name
    };
    // Quote Postgres table name if needed (mixed-case)
    const needsQuoting = mapping.pgTable !== mapping.pgTable.toLowerCase();
    const pgTableRef = needsQuoting ? `"${mapping.pgTable}"` : mapping.pgTable;
    const pgSchemaRef = `"${mapping.pgSchema}"`; // Always quote schema for consistency
    // 1) SQL -> PG direction
    let sqlResult;
    if (hasUpdatedAt && lastSqlSync) {
        // #region agent log
        fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:379', message: 'SQL->PG incremental query', data: { table: mapping.sqlTable, lastSync: lastSqlSync.toISOString(), updatedAtCol: updatedAtSqlCol }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'D' }) }).catch(() => { });
        // #endregion
        sqlResult = await sqlPool.request()
            .input('lastSync', db_1.sql.DateTime2, lastSqlSync)
            .query(`
        SELECT *
        FROM [${mapping.sqlSchema}].[${mapping.sqlTable}]
        WHERE [${updatedAtSqlCol}] > @lastSync
        ORDER BY [${updatedAtSqlCol}]
      `);
    }
    else {
        if (!hasUpdatedAt && lastSqlSync) {
            console.warn(`⚠️  Table ${mapping.sqlSchema}.${mapping.sqlTable} lacks UpdatedAt column; performing full scan`);
        }
        // #region agent log
        fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:392', message: 'SQL->PG full scan', data: { table: mapping.sqlTable, hasUpdatedAt, lastSqlSync: lastSqlSync?.toISOString() || null }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'D' }) }).catch(() => { });
        // #endregion
        sqlResult = await sqlPool.request()
            .query(`SELECT * FROM [${mapping.sqlSchema}].[${mapping.sqlTable}]`);
    }
    metrics.fetchedSql = sqlResult.recordset.length;
    // #region agent log
    fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:396', message: 'SQL->PG records fetched', data: { table: mapping.sqlTable, count: sqlResult.recordset.length, requestIds: sqlResult.recordset.slice(0, 10).map((r) => r.RequestID || r.requestID || r.id) }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'D' }) }).catch(() => { });
    // #endregion
    if (sqlResult.recordset.length > 0) {
        // Use keys from columnMap as the source of truth for which columns to sync
        // If columnMap is defined, use only its keys (SQL columns); otherwise use all SQL columns
        const sqlColumns = columnMap && Object.keys(columnMap).length > 0
            ? Object.keys(columnMap) // Use columnMap keys as the definitive list
            : Object.keys(sqlResult.recordset[0]); // Fallback to all SQL columns if no mapping
        // Get PG column names (mapped values from columnMap)
        const pgColumns = sqlColumns.map(sqlCol => {
            if (columnMap && columnMap[sqlCol]) {
                return columnMap[sqlCol]; // Use mapped PG column name
            }
            return sqlCol; // Fallback to SQL name if no mapping
        });
        // Use primary key as conflict key (RequestID is now the same in both databases)
        let conflictKeyPg;
        let pgColumnsForUpsert;
        let pgConflict;
        if (mapping.pkPg) {
            conflictKeyPg = mapping.pkPg;
        }
        else {
            // Detect primary key column (try common names)
            const pkSql = mapping.pkSql || sqlColumns.find(col => col.toLowerCase() === 'id' ||
                col === 'Id' ||
                col === 'ID' ||
                col.toLowerCase().endsWith('id')) || sqlColumns[0];
            conflictKeyPg = sqlToPgColumn(pkSql);
        }
        pgColumnsForUpsert = pgColumns;
        pgConflict = pgColumns.map(col => `"${col}" = EXCLUDED."${col}"`).join(', ');
        const pgColumnsQuoted = pgColumnsForUpsert.map(col => `"${col}"`).join(', ');
        const pgValues = pgColumnsForUpsert.map((_, i) => `$${i + 1}`).join(', ');
        // Apply value transforms if defined
        const valueTransforms = mapping.valueTransforms || {};
        let upserted = 0;
        for (const row of sqlResult.recordset) {
            // Build values array, applying transforms
            const values = pgColumnsForUpsert.map(pgCol => {
                // Find the SQL column that maps to this PG column
                const sqlCol = sqlColumns.find(sc => columnMap && columnMap[sc] === pgCol) || pgCol;
                let value = row[sqlCol];
                // Apply transform if defined
                if (valueTransforms[sqlCol]) {
                    value = valueTransforms[sqlCol](value);
                }
                return value;
            });
            try {
                const requestId = row[mapping.pkSql || 'RequestID'] || row.RequestID || row.id;
                // #region agent log
                fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:453', message: 'SQL->PG upsert attempt', data: { table: mapping.sqlTable, requestId, requestStatus: row.requestStatus || row.RequestStatus }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'D' }) }).catch(() => { });
                // #endregion
                await pgPool.query(`
          INSERT INTO ${pgSchemaRef}.${pgTableRef} (${pgColumnsQuoted})
          VALUES (${pgValues})
          ON CONFLICT ("${conflictKeyPg}") DO UPDATE SET ${pgConflict}
        `, values);
                upserted++;
                // #region agent log
                fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:460', message: 'SQL->PG upsert success', data: { table: mapping.sqlTable, requestId }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'D' }) }).catch(() => { });
                // #endregion
            }
            catch (error) {
                // #region agent log
                fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:461', message: 'SQL->PG upsert error', data: { table: mapping.sqlTable, requestId: row[mapping.pkSql || 'RequestID'], error: error.message }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'C' }) }).catch(() => { });
                // #endregion
                console.error(`❌ Failed to upsert row in ${pgSchemaRef}.${pgTableRef}:`, error.message);
                throw error;
            }
        }
        metrics.upsertedPg = upserted;
        await (0, syncState_1.updateSyncState)(mapping.sqlTable, 'SqlToPg');
    }
    // 2) PG -> SQL direction (with conflict resolution)
    const updatedAtPgCol = mapping.updatedAtPg || 'updated_at';
    // Sync PG->SQL: incremental if we have a watermark, full scan on first sync
    if (hasUpdatedAt) {
        let pgResult;
        if (lastPgSync) {
            // Incremental sync: only get records updated since last sync
            // #region agent log
            fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:474', message: 'PG->SQL incremental query', data: { table: mapping.sqlTable, lastPgSync: lastPgSync.toISOString(), updatedAtCol: updatedAtPgCol }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'A' }) }).catch(() => { });
            // #endregion
            pgResult = await pgPool.query(`
        SELECT *
        FROM ${pgSchemaRef}.${pgTableRef}
        WHERE "${updatedAtPgCol}" > $1
        ORDER BY "${updatedAtPgCol}"
      `, [lastPgSync]);
        }
        else {
            // First sync: do full scan to get all records from Postgres
            // #region agent log
            fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:482', message: 'PG->SQL full scan (first sync)', data: { table: mapping.sqlTable, updatedAtCol: updatedAtPgCol }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'E' }) }).catch(() => { });
            // #endregion
            pgResult = await pgPool.query(`
        SELECT *
        FROM ${pgSchemaRef}.${pgTableRef}
        ORDER BY "${updatedAtPgCol}" NULLS LAST, "${mapping.pkPg || 'RequestID'}"
      `);
        }
        metrics.fetchedPg = pgResult.rows.length;
        // #region agent log
        fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:494', message: 'PG->SQL records fetched', data: { table: mapping.sqlTable, count: pgResult.rows.length, requestIds: pgResult.rows.slice(0, 10).map((r) => r.RequestID || r.requestID || r.id), updatedAts: pgResult.rows.slice(0, 10).map((r) => r[updatedAtPgCol]?.toISOString() || null) }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'A' }) }).catch(() => { });
        // #endregion
        if (pgResult.rows.length > 0) {
            // Build reverse mapping: PG column -> SQL column
            const pgToSqlColumn = {};
            if (columnMap && Object.keys(columnMap).length > 0) {
                for (const [sqlCol, pgCol] of Object.entries(columnMap)) {
                    pgToSqlColumn[pgCol] = sqlCol;
                }
            }
            // For each PG row, check if SQL version exists and resolve conflicts
            let upserted = 0;
            for (const pgRow of pgResult.rows) {
                // Use primary key to find SQL row (RequestID is now the same in both databases)
                const pkPgCol = mapping.pkPg || 'RequestID';
                const conflictKeyValue = pgRow[pkPgCol] || pgRow.RequestID || pgRow.id || pgRow.Id || pgRow.ID;
                if (!conflictKeyValue) {
                    console.warn(`⚠️  Skipping row in ${pgSchemaRef}.${pgTableRef}: no primary key found`);
                    continue;
                }
                // Get SQL primary key column name
                const pkSqlCol = mapping.pkSql || 'RequestID';
                const sqlRow = await sqlPool.request()
                    .input('id', db_1.sql.Int, conflictKeyValue)
                    .query(`SELECT *, [${updatedAtSqlCol}] FROM [${mapping.sqlSchema}].[${mapping.sqlTable}] WHERE [${pkSqlCol}] = @id`);
                const pgUpdatedAt = pgRow[updatedAtPgCol] || pgRow.UpdatedAt || pgRow.updatedAt || pgRow.updated_at;
                const sqlUpdatedAt = sqlRow.recordset.length > 0
                    ? (sqlRow.recordset[0][updatedAtSqlCol] || sqlRow.recordset[0].UpdatedAt || sqlRow.recordset[0].updatedAt || sqlRow.recordset[0].updated_at)
                    : null;
                // Conflict resolution: prefer newer UpdatedAt; if tie or missing, prefer SQL Server
                let shouldUpsert = false;
                if (!sqlUpdatedAt) {
                    shouldUpsert = true; // New row
                }
                else if (pgUpdatedAt && new Date(pgUpdatedAt) > new Date(sqlUpdatedAt)) {
                    shouldUpsert = true; // PG is newer
                }
                else if (!pgUpdatedAt && sqlUpdatedAt) {
                    shouldUpsert = false; // SQL has timestamp, PG doesn't - prefer SQL
                }
                else {
                    // Tie or both missing - prefer SQL Server (secure side)
                    shouldUpsert = false;
                }
                // #region agent log
                const pgUpdatedAtStr = pgUpdatedAt ? (pgUpdatedAt instanceof Date ? pgUpdatedAt.toISOString() : (typeof pgUpdatedAt === 'string' ? pgUpdatedAt : new Date(pgUpdatedAt).toISOString())) : null;
                const sqlUpdatedAtStr = sqlUpdatedAt ? (sqlUpdatedAt instanceof Date ? sqlUpdatedAt.toISOString() : (typeof sqlUpdatedAt === 'string' ? sqlUpdatedAt : (isNaN(new Date(sqlUpdatedAt).getTime()) ? String(sqlUpdatedAt) : new Date(sqlUpdatedAt).toISOString()))) : null;
                fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:528', message: 'Conflict resolution decision', data: { table: mapping.sqlTable, requestId: conflictKeyValue, pgUpdatedAt: pgUpdatedAtStr, sqlUpdatedAt: sqlUpdatedAtStr, shouldUpsert, isNewRow: !sqlUpdatedAt }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'B' }) }).catch(() => { });
                // #endregion
                if (shouldUpsert) {
                    // Map PG columns to SQL columns using reverse mapping
                    // Only sync columns that are in the columnMap (exclude deprecated columns like internal_request_id)
                    const pgColumns = Object.keys(pgRow).filter(pgCol => {
                        // Include column if it's in the reverse mapping (meaning it's in columnMap)
                        return pgToSqlColumn[pgCol] !== undefined;
                    });
                    let sqlColumns = pgColumns.map(pgCol => {
                        // Use reverse mapping (must exist since we filtered above)
                        return pgToSqlColumn[pgCol];
                    });
                    // For INSERT operations, exclude IDENTITY columns (they're auto-generated)
                    // BadgeRequest_Contractor.id is an IDENTITY column, so exclude it from INSERTs
                    const isNewRow = sqlRow.recordset.length === 0;
                    if (isNewRow && mapping.sqlTable === 'BadgeRequest_Contractor') {
                        // Remove 'id' from columns for INSERT (let SQL Server generate it)
                        const idIndex = sqlColumns.indexOf('id');
                        if (idIndex !== -1) {
                            sqlColumns = sqlColumns.filter((_, i) => i !== idIndex);
                            pgColumns.splice(idIndex, 1);
                        }
                    }
                    const setClause = sqlColumns.map((col, i) => `[${col}] = @col${i}`).join(', ');
                    const sqlColumnsQuoted = sqlColumns.map(col => `[${col}]`).join(', ');
                    const sqlValues = sqlColumns.map((_, i) => `@col${i}`).join(', ');
                    const request = sqlPool.request();
                    request.input('id', db_1.sql.Int, conflictKeyValue);
                    sqlColumns.forEach((sqlCol, i) => {
                        // Find the PG column that maps to this SQL column
                        const pgCol = pgColumns.find(pc => pgToSqlColumn[pc] === sqlCol) || sqlCol;
                        let value = pgRow[pgCol];
                        // Apply value transforms if defined (for requestStatus to ensure lowercase)
                        if (mapping.valueTransforms && mapping.valueTransforms[sqlCol]) {
                            value = mapping.valueTransforms[sqlCol](value);
                        }
                        // Use appropriate SQL type based on value
                        if (value === null || value === undefined) {
                            request.input(`col${i}`, db_1.sql.NVarChar(db_1.sql.MAX), null);
                        }
                        else if (typeof value === 'string') {
                            request.input(`col${i}`, db_1.sql.NVarChar(db_1.sql.MAX), value);
                        }
                        else if (typeof value === 'number') {
                            request.input(`col${i}`, db_1.sql.Float, value);
                        }
                        else if (value instanceof Date) {
                            request.input(`col${i}`, db_1.sql.DateTime2, value);
                        }
                        else {
                            request.input(`col${i}`, db_1.sql.NVarChar(db_1.sql.MAX), String(value));
                        }
                    });
                    try {
                        if (sqlRow.recordset.length > 0) {
                            // Update existing row
                            // #region agent log
                            fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:571', message: 'Updating SQL row', data: { table: mapping.sqlTable, requestId: conflictKeyValue }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'C' }) }).catch(() => { });
                            // #endregion
                            await request.query(`
                UPDATE [${mapping.sqlSchema}].[${mapping.sqlTable}]
                SET ${setClause}
                WHERE [${mapping.pkSql || 'RequestID'}] = @id
              `);
                        }
                        else {
                            // Insert new row (RequestID comes directly from Postgres)
                            // For BadgeRequest table, RequestID_old is SQL Server-specific and must be set to RequestID for new records
                            let finalSqlColumnsQuoted = sqlColumnsQuoted;
                            let finalSqlValues = sqlValues;
                            if (mapping.sqlTable === 'BadgeRequest' && !sqlColumns.includes('RequestID_old')) {
                                // Add RequestID_old column and set it to RequestID for new records
                                finalSqlColumnsQuoted = sqlColumnsQuoted + ', [RequestID_old]';
                                finalSqlValues = sqlValues + ', @id';
                            }
                            // #region agent log
                            fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:578', message: 'Inserting new SQL row', data: { table: mapping.sqlTable, requestId: conflictKeyValue }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'C' }) }).catch(() => { });
                            // #endregion
                            await request.query(`
                INSERT INTO [${mapping.sqlSchema}].[${mapping.sqlTable}] (${finalSqlColumnsQuoted})
                VALUES (${finalSqlValues})
              `);
                        }
                        upserted++;
                    }
                    catch (error) {
                        // #region agent log
                        fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:585', message: 'PG->SQL upsert error', data: { table: mapping.sqlTable, requestId: conflictKeyValue, error: error.message, isUpdate: sqlRow.recordset.length > 0 }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'C' }) }).catch(() => { });
                        // #endregion
                        console.error(`❌ Failed to upsert row in ${mapping.sqlSchema}.${mapping.sqlTable} (RequestID=${conflictKeyValue}):`, error.message);
                        throw error;
                    }
                }
            }
            metrics.upsertedSql = upserted;
            if (upserted > 0) {
                await (0, syncState_1.updateSyncState)(mapping.sqlTable, 'PgToSql');
            }
        }
    }
    else {
        // Table doesn't have updated_at column - skip PG->SQL sync
        // #region agent log
        fetch('http://127.0.0.1:7242/ingest/67ba2e87-4b8c-493c-a4a1-e4cb724d675b', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ location: 'syncEngine.ts:500', message: 'PG->SQL sync skipped', data: { table: mapping.sqlTable, hasUpdatedAt, reason: 'noUpdatedAtCol' }, timestamp: Date.now(), sessionId: 'debug-session', runId: 'run1', hypothesisId: 'E' }) }).catch(() => { });
        // #endregion
    }
    metrics.durationMs = Date.now() - startTime;
}
/**
 * Filters rows to only include those with valid foreign key references.
 * Skips rows where FK is null, 0, or doesn't exist in the target table.
 */
async function filterRowsWithValidFk(rows, columnMap, pgPool, fkSqlColumn, // SQL FK column name (e.g., "companyID")
fkPgColumn, // PG FK column name (e.g., "companyid")
fkTargetSchema, // FK target schema (e.g., "public")
fkTargetTable, // FK target table (e.g., "company")
fkTargetColumn, // FK target column (e.g., "companyID")
pkSqlColumn, // PK column for logging (e.g., "ContractorID")
metrics) {
    if (rows.length === 0) {
        return rows;
    }
    // Extract distinct FK values > 0 from rows
    const fkValues = new Set();
    for (const row of rows) {
        const fkValue = row[fkSqlColumn];
        if (fkValue != null && fkValue !== 0 && typeof fkValue === 'number') {
            fkValues.add(fkValue);
        }
    }
    if (fkValues.size === 0) {
        // All rows have null/0 FK - filter them all out
        const skipped = rows.length;
        metrics.skippedInvalidFk = skipped;
        for (const row of rows) {
            const pkValue = row[pkSqlColumn];
            const fkValue = row[fkSqlColumn];
            console.warn(`⚠️  Skipping ${pkSqlColumn}=${pkValue}: ${fkSqlColumn} is ${fkValue === null ? 'null' : fkValue === 0 ? '0' : 'invalid'}`);
        }
        return [];
    }
    // Query PG to get valid FK values
    const fkArray = Array.from(fkValues);
    const fkTargetTableRef = fkTargetTable !== fkTargetTable.toLowerCase()
        ? `"${fkTargetTable}"`
        : fkTargetTable;
    const fkTargetSchemaRef = `"${fkTargetSchema}"`;
    // Quote the FK target column (companyID in PG is camelCase, needs quoting)
    const fkTargetColumnRef = `"${fkTargetColumn}"`;
    const validFkResult = await pgPool.query(`
    SELECT ${fkTargetColumnRef}
    FROM ${fkTargetSchemaRef}.${fkTargetTableRef}
    WHERE ${fkTargetColumnRef} = ANY($1::bigint[])
  `, [fkArray]);
    const validFkSet = new Set();
    for (const row of validFkResult.rows) {
        // Try both original and lowercase column names (Postgres returns lowercase by default unless quoted)
        const value = row[fkTargetColumn] || row[fkTargetColumn.toLowerCase()] || row[fkTargetColumn.toUpperCase()];
        if (value != null) {
            validFkSet.add(Number(value));
        }
    }
    // Filter rows: keep only those with valid FK
    const validRows = [];
    let skipped = 0;
    for (const row of rows) {
        const fkValue = row[fkSqlColumn];
        const pkValue = row[pkSqlColumn];
        // Skip if FK is null, 0, or not in valid set
        if (fkValue == null || fkValue === 0 || !validFkSet.has(Number(fkValue))) {
            skipped++;
            const reason = fkValue == null
                ? 'null'
                : fkValue === 0
                    ? '0'
                    : `not found in ${fkTargetSchema}.${fkTargetTable}`;
            console.warn(`⚠️  Skipping ${pkSqlColumn}=${pkValue}: ${fkSqlColumn}=${fkValue} (${reason})`);
            continue;
        }
        validRows.push(row);
    }
    metrics.skippedInvalidFk = skipped;
    if (skipped > 0) {
        console.log(`ℹ️  Filtered ${skipped} row(s) with invalid FK out of ${rows.length} total rows`);
    }
    return validRows;
}
/**
 * Logs Postgres pool status for debugging connection issues.
 */
function logPool(label, pool) {
    console.log(`[pgpool ${label}] total=${pool.totalCount} idle=${pool.idleCount} waiting=${pool.waitingCount}`);
}
/**
 * Retries a function only on Postgres connection acquisition timeout errors.
 * Does not retry on FK violations, column errors, or data errors.
 */
async function withPgRetry(fn, label) {
    const delays = [2000, 5000, 10000];
    for (let i = 0; i <= delays.length; i++) {
        try {
            await fn();
            return;
        }
        catch (e) {
            if (i < delays.length &&
                typeof e.message === "string" &&
                e.message.includes("timeout exceeded when trying to connect")) {
                console.warn(`[${label}] PG timeout, retrying in ${delays[i]}ms`);
                await new Promise(r => setTimeout(r, delays[i]));
                continue;
            }
            throw e;
        }
    }
}
/**
 * Checks if a SQL Server table has an UpdatedAt column.
 */
async function checkHasUpdatedAtColumn(pool, schema, table, columnName = 'UpdatedAt') {
    try {
        const result = await pool.request()
            .input('schema', db_1.sql.NVarChar(100), schema)
            .input('table', db_1.sql.NVarChar(100), table)
            .input('column', db_1.sql.NVarChar(100), columnName)
            .query(`
        SELECT COLUMN_NAME
        FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = @schema
          AND TABLE_NAME = @table
          AND COLUMN_NAME = @column
      `);
        return result.recordset.length > 0;
    }
    catch {
        return false;
    }
}
/**
 * Main sync function that processes all tables according to SYNC_PLAN.
 */
async function runSync() {
    const allMetrics = [];
    // Sync one-way tables (SQL -> PG only)
    for (const mapping of syncPlan_1.SYNC_PLAN.sqlToPgOnly) {
        const metrics = {
            tableName: `${mapping.sqlSchema}.${mapping.sqlTable} -> ${mapping.pgSchema}.${mapping.pgTable}`,
            direction: 'SqlToPg',
            fetchedSql: 0,
            fetchedPg: 0,
            upsertedPg: 0,
            upsertedSql: 0,
            durationMs: 0,
            hasUpdatedAt: false,
            skippedInvalidFk: 0,
            valueTransformsApplied: 0,
        };
        try {
            console.log(`[${new Date().toISOString()}] Syncing one-way: ${mapping.sqlSchema}.${mapping.sqlTable} -> ${mapping.pgSchema}.${mapping.pgTable}`);
            const pgPool = (0, pg_1.getPgPool)();
            logPool(`before ${mapping.pgTable}`, pgPool);
            await withPgRetry(() => syncOneWayTable(mapping, metrics), `sync ${mapping.sqlTable}`);
            logPool(`after ${mapping.pgTable}`, pgPool);
            allMetrics.push(metrics);
            const skippedMsg = metrics.skippedInvalidFk > 0
                ? `, skipped FK=${metrics.skippedInvalidFk}`
                : '';
            const transformMsg = metrics.valueTransformsApplied > 0
                ? `, transforms=${metrics.valueTransformsApplied}`
                : '';
            console.log(`[${new Date().toISOString()}] ✅ ${mapping.sqlSchema}.${mapping.sqlTable}: ` +
                `fetched SQL=${metrics.fetchedSql}, upserted PG=${metrics.upsertedPg}${skippedMsg}${transformMsg}, ` +
                `duration=${metrics.durationMs}ms`);
        }
        catch (error) {
            console.error(`[${new Date().toISOString()}] ❌ Failed to sync ${mapping.sqlSchema}.${mapping.sqlTable}:`, error.message);
            throw error;
        }
    }
    // Sync bidirectional tables
    for (const mapping of syncPlan_1.SYNC_PLAN.bidirectional) {
        const metrics = {
            tableName: `${mapping.sqlSchema}.${mapping.sqlTable} <-> ${mapping.pgSchema}.${mapping.pgTable}`,
            direction: 'SqlToPg',
            fetchedSql: 0,
            fetchedPg: 0,
            upsertedPg: 0,
            upsertedSql: 0,
            durationMs: 0,
            hasUpdatedAt: false,
            skippedInvalidFk: 0,
            valueTransformsApplied: 0,
        };
        try {
            console.log(`[${new Date().toISOString()}] Syncing bidirectional: ${mapping.sqlSchema}.${mapping.sqlTable} <-> ${mapping.pgSchema}.${mapping.pgTable}`);
            const pgPool = (0, pg_1.getPgPool)();
            logPool(`before ${mapping.pgTable}`, pgPool);
            await withPgRetry(() => syncBidirectionalTable(mapping, metrics), `sync ${mapping.sqlTable}`);
            logPool(`after ${mapping.pgTable}`, pgPool);
            allMetrics.push(metrics);
            console.log(`[${new Date().toISOString()}] ✅ ${mapping.sqlSchema}.${mapping.sqlTable}: ` +
                `fetched SQL=${metrics.fetchedSql}, fetched PG=${metrics.fetchedPg}, ` +
                `upserted PG=${metrics.upsertedPg}, upserted SQL=${metrics.upsertedSql}, ` +
                `duration=${metrics.durationMs}ms`);
        }
        catch (error) {
            console.error(`[${new Date().toISOString()}] ❌ Failed to sync ${mapping.sqlSchema}.${mapping.sqlTable}:`, error.message);
            throw error;
        }
    }
    return allMetrics;
}
