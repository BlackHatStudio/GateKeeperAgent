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
  
  console.log("=== Verifying Exact Record Count ===\n");
  
  // Count without any filters
  const count1 = await pool.request().query('SELECT COUNT(*) as count FROM gk.BadgeRequest');
  console.log(`COUNT(*) FROM gk.BadgeRequest: ${count1.recordset[0].count}`);
  
  // Count with explicit schema/table
  const count2 = await pool.request().query('SELECT COUNT(*) as count FROM [gk].[BadgeRequest]');
  console.log(`COUNT(*) FROM [gk].[BadgeRequest]: ${count2.recordset[0].count}`);
  
  // Get all RequestIDs to verify
  const allIds = await pool.request().query('SELECT RequestID FROM gk.BadgeRequest ORDER BY RequestID');
  console.log(`\nActual RequestIDs retrieved: ${allIds.recordset.length}`);
  console.log(`RequestID range: ${allIds.recordset[0].RequestID} to ${allIds.recordset[allIds.recordset.length - 1].RequestID}`);
  
  // Check if there are any NULL RequestIDs
  const nullCheck = await pool.request().query('SELECT COUNT(*) as count FROM gk.BadgeRequest WHERE RequestID IS NULL');
  console.log(`Records with NULL RequestID: ${nullCheck.recordset[0].count}`);
  
  // List all RequestIDs
  console.log(`\nAll RequestIDs: ${allIds.recordset.map(r => r.RequestID).join(', ')}`);
  
  // Check for a view named BadgeRequest
  const viewCheck = await pool.request().query(`
    SELECT TABLE_SCHEMA, TABLE_NAME 
    FROM INFORMATION_SCHEMA.VIEWS 
    WHERE TABLE_SCHEMA = 'gk' AND TABLE_NAME = 'BadgeRequest'
  `);
  if (viewCheck.recordset.length > 0) {
    console.log("\n⚠️  Found VIEW named gk.BadgeRequest (not a table)");
    viewCheck.recordset.forEach(v => console.log(`  ${v.TABLE_SCHEMA}.${v.TABLE_NAME}`));
  }
  
  await pool.close();
  
  console.log("\n=== Summary ===");
  console.log(`The table gk.BadgeRequest contains exactly ${count1.recordset[0].count} records.`);
  console.log("If you're seeing 92 records, please check:");
  console.log("  1. Are you looking at a VIEW instead of the table?");
  console.log("  2. Are you using a different query or filter?");
  console.log("  3. Are you counting rows including empty/new rows?");
  console.log("  4. Are you looking at a different database or schema?");
  
})().catch(e => {
  console.error('Error:', e.message);
  process.exit(1);
});

