require("dotenv").config();
const sql = require("mssql");
const { Client } = require("pg");
const { URL } = require("url");

(async () => {
  console.log("=== BadgeRequest Sync Diagnostic Script ===\n");

  // Connect to SQL Server
  const sqlConfig = {
    server: process.env.DB_INSTANCE && process.env.DB_INSTANCE.trim().length > 0
      ? `${process.env.DB_SERVER}\\${process.env.DB_INSTANCE}`
      : process.env.DB_SERVER,
    database: process.env.DB_NAME,
    user: process.env.DB_USER,
    password: process.env.DB_PASSWORD,
    options: {
      encrypt: String(process.env.DB_ENCRYPT || '').toLowerCase() === 'true',
      trustServerCertificate: String(process.env.DB_TRUST_SERVER_CERT || '').toLowerCase() === 'true',
      port: process.env.DB_PORT ? Number(process.env.DB_PORT) : undefined,
    },
  };

  if (String(process.env.DB_AUTH || 'sql').toLowerCase() === 'windows') {
    sqlConfig.authentication = {
      type: 'ntlm',
      options: {},
    };
  }

  const sqlPool = await sql.connect(sqlConfig);
  console.log("✅ Connected to SQL Server\n");

  // Connect to Postgres
  const pgUrl = new URL(process.env.PG_CONNECTION_STRING);
  const pgClient = new Client({
    host: pgUrl.hostname,
    port: Number(pgUrl.port || 5432),
    database: pgUrl.pathname.replace("/", "") || "postgres",
    user: decodeURIComponent(pgUrl.username),
    password: decodeURIComponent(pgUrl.password),
    ssl: { rejectUnauthorized: false },
  });

  await pgClient.connect();
  console.log("✅ Connected to Postgres\n");

  try {
    // Step 1: Get counts
    console.log("--- Step 1: Record Counts ---");
    const sqlCountResult = await sqlPool.request().query(`
      SELECT COUNT(*) as count FROM gk.BadgeRequest
    `);
    const sqlCount = sqlCountResult.recordset[0].count;
    console.log(`SQL Server (gk.BadgeRequest): ${sqlCount} records`);
    
    // Get RequestID range to show gaps
    const sqlRangeResult = await sqlPool.request().query(`
      SELECT MIN(RequestID) as min_id, MAX(RequestID) as max_id, COUNT(*) as count
      FROM gk.BadgeRequest
    `);
    const sqlRange = sqlRangeResult.recordset[0];
    console.log(`SQL Server RequestID range: ${sqlRange.min_id} to ${sqlRange.max_id} (${sqlRange.count} actual records)`);
    console.log(`Note: If you see 92 records, you might be viewing RequestIDs 1-92 including gaps, or a different table/view`);

    const pgCountResult = await pgClient.query(`
      SELECT COUNT(*)::int as count FROM public."BadgeRequest"
    `);
    const pgCount = pgCountResult.rows[0].count;
    console.log(`Postgres (public.BadgeRequest): ${pgCount} records`);
    console.log(`Discrepancy: ${sqlCount - pgCount} records missing in Postgres\n`);

    // Step 2: Get all SQL Server records
    console.log("--- Step 2: SQL Server BadgeRequest Records ---");
    const sqlRecordsResult = await sqlPool.request().query(`
      SELECT 
        RequestID,
        portal_request_id,
        synced_to_portal,
        updated_at,
        created_at
      FROM gk.BadgeRequest
      ORDER BY RequestID
    `);
    const sqlRecords = sqlRecordsResult.recordset;
    console.log(`Retrieved ${sqlRecords.length} SQL Server records\n`);

    // Step 3: Get all Postgres records
    console.log("--- Step 3: Postgres BadgeRequest Records ---");
    const pgRecordsResult = await pgClient.query(`
      SELECT 
        "RequestID",
        "internal_request_id",
        "synced_to_secure",
        "updated_at",
        "created_at"
      FROM public."BadgeRequest"
      ORDER BY "RequestID"
    `);
    const pgRecords = pgRecordsResult.rows;
    console.log(`Retrieved ${pgRecords.length} Postgres records\n`);

    // Step 4: Build mapping sets
    const sqlRequestIds = new Set(sqlRecords.map(r => r.RequestID));
    const pgInternalRequestIds = new Set(
      pgRecords
        .map(r => r.internal_request_id)
        .filter(id => id != null)
    );
    const pgRequestIds = new Set(pgRecords.map(r => r.RequestID));

    // Step 5: Find missing records
    console.log("--- Step 4: Missing Records Analysis ---");
    const missingInPostgres = sqlRecords.filter(sqlRec => {
      // Check if SQL RequestID exists as internal_request_id in Postgres
      return !pgInternalRequestIds.has(sqlRec.RequestID);
    });

    console.log(`\nSQL records missing in Postgres: ${missingInPostgres.length}`);
    if (missingInPostgres.length > 0) {
      console.log("\nMissing SQL RequestIDs:");
      missingInPostgres.forEach(rec => {
        console.log(`  - RequestID: ${rec.RequestID}, portal_request_id: ${rec.portal_request_id}, synced_to_portal: ${rec.synced_to_portal}, updated_at: ${rec.updated_at}`);
      });
    }

    // Find Postgres records that might be orphaned (have internal_request_id but SQL record doesn't exist)
    const orphanedInPostgres = pgRecords.filter(pgRec => {
      if (pgRec.internal_request_id == null) return false;
      return !sqlRequestIds.has(pgRec.internal_request_id);
    });

    console.log(`\nPostgres records with invalid internal_request_id: ${orphanedInPostgres.length}`);
    if (orphanedInPostgres.length > 0) {
      console.log("\nOrphaned Postgres records:");
      orphanedInPostgres.forEach(rec => {
        console.log(`  - RequestID: ${rec.RequestID}, internal_request_id: ${rec.internal_request_id}`);
      });
    }

    // Step 6: Analyze sync flags
    console.log("\n--- Step 5: Sync Flag Analysis ---");
    const sqlNotSynced = sqlRecords.filter(r => r.synced_to_portal === 0 || r.synced_to_portal == null);
    const sqlWithPortalId = sqlRecords.filter(r => r.portal_request_id != null);
    const sqlWithoutPortalId = sqlRecords.filter(r => r.portal_request_id == null);

    console.log(`SQL records with synced_to_portal = 0 or NULL: ${sqlNotSynced.length}`);
    console.log(`SQL records with portal_request_id set: ${sqlWithPortalId.length}`);
    console.log(`SQL records without portal_request_id: ${sqlWithoutPortalId.length}`);

    const pgNotSynced = pgRecords.filter(r => r.synced_to_secure === false || r.synced_to_secure == null);
    const pgWithInternalId = pgRecords.filter(r => r.internal_request_id != null);
    const pgWithoutInternalId = pgRecords.filter(r => r.internal_request_id == null);

    console.log(`\nPostgres records with synced_to_secure = false or NULL: ${pgNotSynced.length}`);
    console.log(`Postgres records with internal_request_id set: ${pgWithInternalId.length}`);
    console.log(`Postgres records without internal_request_id (portal-created): ${pgWithoutInternalId.length}`);

    // Step 7: Check SyncState
    console.log("\n--- Step 6: SyncState Watermark Analysis ---");
    const syncStateResult = await sqlPool.request().query(`
      SELECT 
        TableName,
        Direction,
        LastSuccessUtc,
        LastPgUpdatedAt
      FROM gk.SyncState
      WHERE TableName = 'BadgeRequest'
    `);
    
    if (syncStateResult.recordset.length === 0) {
      console.log("No SyncState records found for BadgeRequest (will trigger full sync)");
    } else {
      syncStateResult.recordset.forEach(state => {
        console.log(`\nDirection: ${state.Direction}`);
        console.log(`  LastSuccessUtc: ${state.LastSuccessUtc}`);
        console.log(`  LastPgUpdatedAt: ${state.LastPgUpdatedAt || 'NULL'}`);
      });
    }

    // Step 8: Summary and recommendations
    console.log("\n--- Step 7: Summary and Recommendations ---");
    console.log("\nFindings:");
    console.log(`  1. SQL Server has ${sqlCount} records, Postgres has ${pgCount} records`);
    console.log(`  2. ${missingInPostgres.length} SQL records are missing in Postgres`);
    console.log(`  3. ${orphanedInPostgres.length} Postgres records have invalid internal_request_id`);
    console.log(`  4. ${sqlNotSynced.length} SQL records are not marked as synced`);
    console.log(`  5. ${pgWithoutInternalId.length} Postgres records are portal-created (no internal_request_id)`);

    console.log("\nRecommendations:");
    if (missingInPostgres.length > 0) {
      console.log("  - Missing records need to be synced from SQL Server to Postgres");
      if (syncStateResult.recordset.length > 0) {
        const sqlToPgState = syncStateResult.recordset.find(s => s.Direction === 'SqlToPg');
        if (sqlToPgState && sqlToPgState.LastSuccessUtc) {
          const oldestMissing = missingInPostgres.reduce((oldest, rec) => {
            const recDate = new Date(rec.updated_at);
            return !oldest || recDate < oldest ? recDate : oldest;
          }, null);
          if (oldestMissing && oldestMissing < new Date(sqlToPgState.LastSuccessUtc)) {
            console.log("  - SyncState watermark may be blocking older records - consider resetting");
          }
        }
      }
    }
    if (sqlNotSynced.length > 0) {
      console.log("  - Some SQL records are not marked as synced - may need flag reset");
    }
    if (orphanedInPostgres.length > 0) {
      console.log("  - Some Postgres records reference non-existent SQL records - may need cleanup");
    }

    console.log("\n=== Diagnostic Complete ===\n");

  } catch (error) {
    console.error("❌ Error during diagnosis:", error.message);
    console.error(error);
    process.exit(1);
  } finally {
    await sqlPool.close();
    await pgClient.end();
  }
})().catch((e) => {
  console.error("❌ Fatal error:", e.message);
  console.error(e);
  process.exit(1);
});

