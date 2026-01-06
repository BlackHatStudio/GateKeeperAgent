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
  
  // Check for views
  const views = await pool.request().query(`
    SELECT TABLE_SCHEMA, TABLE_NAME 
    FROM INFORMATION_SCHEMA.VIEWS 
    WHERE TABLE_SCHEMA = 'gk' 
      AND (TABLE_NAME LIKE '%adge%equest%' OR TABLE_NAME LIKE '%BadgeRequest%')
    ORDER BY TABLE_NAME
  `);
  
  console.log("BadgeRequest views found:");
  if (views.recordset.length === 0) {
    console.log("  (none)");
  } else {
    views.recordset.forEach(v => {
      console.log(`  ${v.TABLE_SCHEMA}.${v.TABLE_NAME}`);
    });
  }
  
  // Get counts from both tables
  const count1 = await pool.request().query('SELECT COUNT(*) as count FROM gk.BadgeRequest');
  const count2 = await pool.request().query('SELECT COUNT(*) as count FROM gk.badge_request');
  
  console.log(`\ngk.BadgeRequest count: ${count1.recordset[0].count}`);
  console.log(`gk.badge_request count: ${count2.recordset[0].count}`);
  console.log(`Total across both tables: ${count1.recordset[0].count + count2.recordset[0].count}`);
  
  // Get RequestID ranges
  const range1 = await pool.request().query(`
    SELECT MIN(RequestID) as min_id, MAX(RequestID) as max_id, COUNT(*) as count
    FROM gk.BadgeRequest
  `);
  console.log(`\ngk.BadgeRequest RequestID range: ${range1.recordset[0].min_id} to ${range1.recordset[0].max_id} (${range1.recordset[0].count} records)`);
  
  const range2 = await pool.request().query(`
    SELECT MIN(RequestID) as min_id, MAX(RequestID) as max_id, COUNT(*) as count
    FROM gk.badge_request
  `);
  console.log(`gk.badge_request RequestID range: ${range2.recordset[0].min_id} to ${range2.recordset[0].max_id} (${range2.recordset[0].count} records)`);
  
  // Get all unique RequestIDs
  const allRecords = await pool.request().query(`
    SELECT RequestID FROM gk.BadgeRequest 
    UNION 
    SELECT RequestID FROM gk.badge_request 
    ORDER BY RequestID
  `);
  console.log(`\nTotal unique RequestIDs: ${allRecords.recordset.length}`);
  console.log(`RequestID range: ${allRecords.recordset[0].RequestID} to ${allRecords.recordset[allRecords.recordset.length - 1].RequestID}`);
  
  // Check if there are gaps
  const gaps = [];
  for (let i = 1; i < allRecords.recordset.length; i++) {
    const prev = allRecords.recordset[i - 1].RequestID;
    const curr = allRecords.recordset[i].RequestID;
    if (curr - prev > 1) {
      gaps.push(`${prev + 1} to ${curr - 1}`);
    }
  }
  if (gaps.length > 0) {
    console.log(`\nGaps in RequestID sequence: ${gaps.join(', ')}`);
  }
  
  await pool.close();
})().catch(e => {
  console.error('Error:', e.message);
  process.exit(1);
});

