require("dotenv").config();
const sql = require("mssql");

(async () => {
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

  const pool = await sql.connect(sqlConfig);
  
  // Check columns in both tables
  console.log("=== Table Structures ===\n");
  
  const cols1 = await pool.request().query(`
    SELECT COLUMN_NAME, DATA_TYPE 
    FROM INFORMATION_SCHEMA.COLUMNS 
    WHERE TABLE_SCHEMA = 'gk' AND TABLE_NAME = 'BadgeRequest'
    ORDER BY ORDINAL_POSITION
  `);
  console.log("gk.BadgeRequest columns:");
  cols1.recordset.forEach(c => console.log(`  ${c.COLUMN_NAME} (${c.DATA_TYPE})`));
  
  const cols2 = await pool.request().query(`
    SELECT COLUMN_NAME, DATA_TYPE 
    FROM INFORMATION_SCHEMA.COLUMNS 
    WHERE TABLE_SCHEMA = 'gk' AND TABLE_NAME = 'badge_request'
    ORDER BY ORDINAL_POSITION
  `);
  console.log("\ngk.badge_request columns:");
  cols2.recordset.forEach(c => console.log(`  ${c.COLUMN_NAME} (${c.DATA_TYPE})`));
  
  // Get all RequestIDs from BadgeRequest to see the actual sequence
  console.log("\n=== RequestID Analysis ===\n");
  const allIds = await pool.request().query(`
    SELECT RequestID 
    FROM gk.BadgeRequest 
    ORDER BY RequestID
  `);
  
  console.log(`Total RequestIDs in gk.BadgeRequest: ${allIds.recordset.length}`);
  console.log(`RequestID range: ${allIds.recordset[0].RequestID} to ${allIds.recordset[allIds.recordset.length - 1].RequestID}`);
  
  // List all RequestIDs
  console.log("\nAll RequestIDs:");
  const idList = allIds.recordset.map(r => r.RequestID).join(', ');
  console.log(idList);
  
  // Check if user might be looking at a filtered view or different query
  console.log("\n=== Checking for missing records ===\n");
  console.log("If you see 92 records, they might be:");
  console.log("1. A view that combines multiple tables");
  console.log("2. Records from a different schema");
  console.log("3. A filtered query showing a different count");
  
  // Check all schemas for BadgeRequest tables
  const allTables = await pool.request().query(`
    SELECT TABLE_SCHEMA, TABLE_NAME 
    FROM INFORMATION_SCHEMA.TABLES 
    WHERE TABLE_NAME LIKE '%adge%equest%'
    ORDER BY TABLE_SCHEMA, TABLE_NAME
  `);
  console.log("\nAll BadgeRequest tables across all schemas:");
  allTables.recordset.forEach(t => {
    console.log(`  ${t.TABLE_SCHEMA}.${t.TABLE_NAME}`);
  });
  
  await pool.close();
})().catch(e => {
  console.error('Error:', e.message);
  process.exit(1);
});

