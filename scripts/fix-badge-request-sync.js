require("dotenv").config();
const sql = require("mssql");
const { Client } = require("pg");
const { URL } = require("url");

(async () => {
  console.log("=== BadgeRequest Sync Fix Script ===\n");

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
    // Step 1: Get all SQL records with portal_request_id mapping
    console.log("--- Step 1: Building SQL→PG RequestID Mapping ---");
    const sqlRecordsResult = await sqlPool.request().query(`
      SELECT 
        RequestID,
        portal_request_id,
        synced_to_portal,
        updated_at
      FROM gk.BadgeRequest
      WHERE portal_request_id IS NOT NULL
      ORDER BY RequestID
    `);
    const sqlRecords = sqlRecordsResult.recordset;
    console.log(`Found ${sqlRecords.length} SQL records with portal_request_id mapping\n`);

    // Build mapping: portal_request_id (PG RequestID) -> SQL RequestID
    const portalToSqlMapping = new Map();
    sqlRecords.forEach(rec => {
      if (rec.portal_request_id != null) {
        portalToSqlMapping.set(rec.portal_request_id, rec.RequestID);
      }
    });

    // Step 2: Get Postgres records that need fixing
    console.log("--- Step 2: Identifying Postgres Records Needing Fix ---");
    const pgRecordsResult = await pgClient.query(`
      SELECT 
        "RequestID",
        "internal_request_id",
        "synced_to_secure",
        "updated_at"
      FROM public."BadgeRequest"
      WHERE "internal_request_id" IS NOT NULL
      ORDER BY "RequestID"
    `);
    const pgRecords = pgRecordsResult.rows;
    console.log(`Found ${pgRecords.length} Postgres records with internal_request_id\n`);

    // Step 3: Find Postgres records with incorrect internal_request_id
    const recordsToFix = [];
    for (const pgRec of pgRecords) {
      const expectedSqlRequestId = portalToSqlMapping.get(pgRec.RequestID);
      if (expectedSqlRequestId != null && pgRec.internal_request_id !== expectedSqlRequestId) {
        recordsToFix.push({
          pgRequestId: pgRec.RequestID,
          currentInternalId: pgRec.internal_request_id,
          correctInternalId: expectedSqlRequestId,
        });
      }
    }

    console.log(`\nFound ${recordsToFix.length} Postgres records with incorrect internal_request_id:`);
    if (recordsToFix.length > 0) {
      recordsToFix.forEach(rec => {
        console.log(`  - PG RequestID ${rec.pgRequestId}: internal_request_id ${rec.currentInternalId} → ${rec.correctInternalId}`);
      });
    }

    // Step 4: Fix Postgres records
    if (recordsToFix.length > 0) {
      console.log("\n--- Step 3: Fixing Postgres Records ---");
      let fixedCount = 0;
      for (const fix of recordsToFix) {
        try {
          await pgClient.query(`
            UPDATE public."BadgeRequest"
            SET 
              "internal_request_id" = $1,
              "synced_to_secure" = true,
              "synced_to_secure_at" = NOW(),
              "updated_at" = NOW()
            WHERE "RequestID" = $2
          `, [fix.correctInternalId, fix.pgRequestId]);
          fixedCount++;
          console.log(`  ✅ Fixed PG RequestID ${fix.pgRequestId}: internal_request_id ${fix.currentInternalId} → ${fix.correctInternalId}`);
        } catch (error) {
          console.error(`  ❌ Failed to fix PG RequestID ${fix.pgRequestId}:`, error.message);
        }
      }
      console.log(`\nFixed ${fixedCount} Postgres records\n`);
    } else {
      console.log("\nNo Postgres records need fixing\n");
    }

    // Step 5: Find SQL records missing in Postgres
    console.log("--- Step 4: Finding SQL Records Missing in Postgres ---");
    const allSqlRecordsResult = await sqlPool.request().query(`
      SELECT RequestID, portal_request_id, updated_at
      FROM gk.BadgeRequest
      ORDER BY RequestID
    `);
    const allSqlRecords = allSqlRecordsResult.recordset;

    const allPgInternalIdsResult = await pgClient.query(`
      SELECT "internal_request_id"
      FROM public."BadgeRequest"
      WHERE "internal_request_id" IS NOT NULL
    `);
    const pgInternalIds = new Set(allPgInternalIdsResult.rows.map(r => r.internal_request_id));

    const missingInPostgres = allSqlRecords.filter(sqlRec => !pgInternalIds.has(sqlRec.RequestID));
    console.log(`Found ${missingInPostgres.length} SQL records missing in Postgres:`);
    if (missingInPostgres.length > 0) {
      missingInPostgres.forEach(rec => {
        console.log(`  - SQL RequestID ${rec.RequestID}, portal_request_id: ${rec.portal_request_id || 'NULL'}`);
      });
      console.log("\nThese records will be synced when the sync agent runs next\n");
    } else {
      console.log("All SQL records exist in Postgres\n");
    }

    // Step 6: Reset SyncState to force full sync
    console.log("--- Step 5: Resetting SyncState Watermarks ---");
    const resetResult = await sqlPool.request().query(`
      DELETE FROM gk.SyncState
      WHERE TableName = 'BadgeRequest'
    `);
    console.log(`✅ Cleared SyncState for BadgeRequest (will trigger full sync on next run)\n`);

    // Step 7: Reset synced_to_portal flags for records that need re-sync
    if (missingInPostgres.length > 0) {
      console.log("--- Step 6: Resetting Sync Flags for Missing Records ---");
      const requestIds = missingInPostgres.map(r => r.RequestID);
      const request = sqlPool.request();
      requestIds.forEach((id, i) => {
        request.input(`id${i}`, sql.Int, id);
      });
      
      const placeholders = requestIds.map((_, i) => `@id${i}`).join(', ');
      const resetFlagsResult = await request.query(`
        UPDATE gk.BadgeRequest
        SET synced_to_portal = 0
        WHERE RequestID IN (${placeholders})
      `);
      console.log(`✅ Reset synced_to_portal flags for ${missingInPostgres.length} SQL records\n`);
    }

    // Step 8: Summary
    console.log("--- Step 7: Summary ---");
    console.log("\nActions completed:");
    console.log(`  1. Fixed ${recordsToFix.length} Postgres records with incorrect internal_request_id`);
    console.log(`  2. Identified ${missingInPostgres.length} SQL records missing in Postgres`);
    console.log(`  3. Reset SyncState watermarks to force full sync`);
    if (missingInPostgres.length > 0) {
      console.log(`  4. Reset synced_to_portal flags for missing records`);
    }
    console.log("\nNext steps:");
    console.log("  1. Restart the GateKeeperAgent service or run sync manually");
    console.log("  2. Monitor sync logs to ensure all records sync successfully");
    console.log("  3. Run diagnostic script again to verify sync completion");

    console.log("\n=== Fix Complete ===\n");

  } catch (error) {
    console.error("❌ Error during fix:", error.message);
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

