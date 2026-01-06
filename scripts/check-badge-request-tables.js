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
  
  // Find all BadgeRequest tables
  const tables = await pool.request().query(`
    SELECT TABLE_SCHEMA, TABLE_NAME 
    FROM INFORMATION_SCHEMA.TABLES 
    WHERE TABLE_SCHEMA = 'gk' 
      AND (TABLE_NAME LIKE '%adge%equest%' OR TABLE_NAME LIKE '%BadgeRequest%')
    ORDER BY TABLE_NAME
  `);
  
  console.log("BadgeRequest tables found:");
  tables.recordset.forEach(t => {
    console.log(`  ${t.TABLE_SCHEMA}.${t.TABLE_NAME}`);
  });
  
  // Check counts for both possible table names
  try {
    const count1 = await pool.request().query('SELECT COUNT(*) as count FROM gk.BadgeRequest');
    console.log(`\ngk.BadgeRequest count: ${count1.recordset[0].count}`);
  } catch (e) {
    console.log(`\ngk.BadgeRequest: Error - ${e.message}`);
  }
  
  try {
    const count2 = await pool.request().query('SELECT COUNT(*) as count FROM gk.badge_request');
    console.log(`gk.badge_request count: ${count2.recordset[0].count}`);
  } catch (e) {
    console.log(`gk.badge_request: Error - ${e.message}`);
  }
  
  // Get RequestID range for BadgeRequest
  try {
    const range = await pool.request().query(`
      SELECT MIN(RequestID) as min_id, MAX(RequestID) as max_id, COUNT(*) as count
      FROM gk.BadgeRequest
    `);
    console.log(`\ngk.BadgeRequest RequestID range:`);
    console.log(`  Min: ${range.recordset[0].min_id}, Max: ${range.recordset[0].max_id}, Count: ${range.recordset[0].count}`);
  } catch (e) {
    console.log(`\ngk.BadgeRequest range query error: ${e.message}`);
  }
  
  await pool.close();
})().catch(e => {
  console.error('Error:', e.message);
  process.exit(1);
});

