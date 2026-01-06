require("dotenv").config();
const sql = require("mssql");
const { Client } = require("pg");
const { URL } = require("url");

(async () => {
  console.log("=== Identifying Dependent Tables ===\n");
  
  // SQL Server connection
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
  const sqlPool = await sql.connect(sqlConfig);
  
  // Postgres connection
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
  
  try {
    // SQL Server dependent tables
    console.log("SQL Server - Tables with FK to BadgeRequest.RequestID:");
    const sqlFks = await sqlPool.request().query(`
      SELECT 
        OBJECT_SCHEMA_NAME(fk.parent_object_id) AS ParentSchema,
        OBJECT_NAME(fk.parent_object_id) AS ParentTable,
        COL_NAME(fc.parent_object_id, fc.parent_column_id) AS ParentColumn,
        fk.name AS ForeignKeyName,
        fk.delete_referential_action_desc AS DeleteAction,
        fk.update_referential_action_desc AS UpdateAction
      FROM sys.foreign_keys fk
      INNER JOIN sys.foreign_key_columns fc ON fk.object_id = fc.constraint_object_id
      WHERE OBJECT_SCHEMA_NAME(fk.referenced_object_id) = 'gk'
        AND OBJECT_NAME(fk.referenced_object_id) = 'BadgeRequest'
        AND COL_NAME(fc.referenced_object_id, fc.referenced_column_id) = 'RequestID'
    `);
    
    if (sqlFks.recordset.length === 0) {
      console.log("  (none found)");
    } else {
      sqlFks.recordset.forEach(fk => {
        console.log(`  ${fk.ParentSchema}.${fk.ParentTable}.${fk.ParentColumn}`);
        console.log(`    FK: ${fk.ForeignKeyName}`);
        console.log(`    Delete Action: ${fk.DeleteAction}, Update Action: ${fk.UpdateAction}`);
        
        // Get record count
        sqlPool.request().query(`
          SELECT COUNT(*) as count 
          FROM [${fk.ParentSchema}].[${fk.ParentTable}]
        `).then(result => {
          console.log(`    Record Count: ${result.recordset[0].count}`);
        }).catch(() => {});
      });
    }
    
    // Postgres dependent tables
    console.log("\nPostgres - Tables with FK to BadgeRequest.RequestID:");
    const pgFks = await pgClient.query(`
      SELECT
        tc.table_schema AS parent_schema,
        tc.table_name AS parent_table,
        kcu.column_name AS parent_column,
        tc.constraint_name,
        rc.delete_rule,
        rc.update_rule
      FROM information_schema.table_constraints tc
      INNER JOIN information_schema.key_column_usage kcu
        ON tc.constraint_name = kcu.constraint_name
        AND tc.table_schema = kcu.table_schema
      INNER JOIN information_schema.constraint_column_usage ccu
        ON ccu.constraint_name = tc.constraint_name
      INNER JOIN information_schema.referential_constraints rc
        ON rc.constraint_name = tc.constraint_name
      WHERE tc.constraint_type = 'FOREIGN KEY'
        AND ccu.table_schema = 'public'
        AND ccu.table_name = 'BadgeRequest'
        AND ccu.column_name = 'RequestID'
    `);
    
    if (pgFks.rows.length === 0) {
      console.log("  (none found)");
    } else {
      for (const fk of pgFks.rows) {
        console.log(`  ${fk.parent_schema}.${fk.parent_table}.${fk.parent_column}`);
        console.log(`    FK: ${fk.constraint_name}`);
        console.log(`    Delete Rule: ${fk.delete_rule}, Update Rule: ${fk.update_rule}`);
        
        // Get record count
        const countResult = await pgClient.query(`
          SELECT COUNT(*) as count 
          FROM "${fk.parent_schema}"."${fk.parent_table}"
        `);
        console.log(`    Record Count: ${countResult.rows[0].count}`);
      }
    }
    
    // Check for BadgeRequest_Gate and BadgeRequest_History
    console.log("\nChecking for other BadgeRequest-related tables:");
    
    const sqlTables = await sqlPool.request().query(`
      SELECT TABLE_SCHEMA, TABLE_NAME
      FROM INFORMATION_SCHEMA.TABLES
      WHERE TABLE_SCHEMA = 'gk'
        AND (TABLE_NAME LIKE '%adge%equest%' OR TABLE_NAME LIKE '%BadgeRequest%')
        AND TABLE_TYPE = 'BASE TABLE'
      ORDER BY TABLE_NAME
    `);
    console.log("\nSQL Server BadgeRequest-related tables:");
    sqlTables.recordset.forEach(t => {
      console.log(`  ${t.TABLE_SCHEMA}.${t.TABLE_NAME}`);
    });
    
    const pgTables = await pgClient.query(`
      SELECT table_schema, table_name
      FROM information_schema.tables
      WHERE table_schema = 'public'
        AND (table_name LIKE '%adge%equest%' OR table_name LIKE '%BadgeRequest%')
        AND table_type = 'BASE TABLE'
      ORDER BY table_name
    `);
    console.log("\nPostgres BadgeRequest-related tables:");
    pgTables.rows.forEach(t => {
      console.log(`  ${t.table_schema}.${t.table_name}`);
    });
    
  } finally {
    await sqlPool.close();
    await pgClient.end();
  }
})().catch(e => {
  console.error('Error:', e.message);
  console.error(e);
  process.exit(1);
});

