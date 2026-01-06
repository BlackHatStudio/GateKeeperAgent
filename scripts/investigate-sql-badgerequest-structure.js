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
  
  console.log("=== SQL Server BadgeRequest Structure Investigation ===\n");
  
  // 1. Check RequestID column definition
  console.log("1. RequestID Column Definition:");
  const colDef = await pool.request().query(`
    SELECT 
      COLUMN_NAME,
      DATA_TYPE,
      IS_NULLABLE,
      COLUMN_DEFAULT,
      CHARACTER_MAXIMUM_LENGTH,
      NUMERIC_PRECISION,
      NUMERIC_SCALE
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'gk' 
      AND TABLE_NAME = 'BadgeRequest'
      AND COLUMN_NAME = 'RequestID'
  `);
  console.log(JSON.stringify(colDef.recordset[0], null, 2));
  
  // Check if RequestID is IDENTITY
  const identityCheck = await pool.request().query(`
    SELECT 
      c.name AS ColumnName,
      c.is_identity,
      ic.seed_value,
      ic.increment_value
    FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    LEFT JOIN sys.identity_columns ic ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE s.name = 'gk'
      AND t.name = 'BadgeRequest'
      AND c.name = 'RequestID'
  `);
  console.log("\nIDENTITY Properties:");
  if (identityCheck.recordset.length > 0) {
    console.log(JSON.stringify(identityCheck.recordset[0], null, 2));
  } else {
    console.log("  (not found)");
  }
  
  // 2. Check constraints (PK, FK, etc.)
  console.log("\n2. Constraints:");
  const constraints = await pool.request().query(`
    SELECT 
      tc.CONSTRAINT_NAME,
      tc.CONSTRAINT_TYPE,
      kcu.COLUMN_NAME
    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
    INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
      ON tc.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME
    WHERE tc.TABLE_SCHEMA = 'gk'
      AND tc.TABLE_NAME = 'BadgeRequest'
      AND kcu.COLUMN_NAME = 'RequestID'
  `);
  constraints.recordset.forEach(c => {
    console.log(`  ${c.CONSTRAINT_TYPE}: ${c.CONSTRAINT_NAME} on ${c.COLUMN_NAME}`);
  });
  
  // 3. Check indexes
  console.log("\n3. Indexes on RequestID:");
  const indexes = await pool.request().query(`
    SELECT 
      i.name AS IndexName,
      i.type_desc AS IndexType,
      i.is_unique,
      i.is_primary_key
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
    INNER JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
    INNER JOIN sys.tables t ON i.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'gk'
      AND t.name = 'BadgeRequest'
      AND c.name = 'RequestID'
  `);
  indexes.recordset.forEach(idx => {
    console.log(`  ${idx.IndexName} (${idx.IndexType}, unique: ${idx.is_unique}, PK: ${idx.is_primary_key})`);
  });
  
  // 4. Check foreign keys referencing BadgeRequest.RequestID
  console.log("\n4. Foreign Keys Referencing BadgeRequest.RequestID:");
  const fks = await pool.request().query(`
    SELECT 
      fk.name AS ForeignKeyName,
      OBJECT_SCHEMA_NAME(fk.parent_object_id) AS ParentSchema,
      OBJECT_NAME(fk.parent_object_id) AS ParentTable,
      COL_NAME(fc.parent_object_id, fc.parent_column_id) AS ParentColumn,
      OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS ReferencedSchema,
      OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable,
      COL_NAME(fc.referenced_object_id, fc.referenced_column_id) AS ReferencedColumn
    FROM sys.foreign_keys fk
    INNER JOIN sys.foreign_key_columns fc ON fk.object_id = fc.constraint_object_id
    WHERE OBJECT_SCHEMA_NAME(fk.referenced_object_id) = 'gk'
      AND OBJECT_NAME(fk.referenced_object_id) = 'BadgeRequest'
      AND COL_NAME(fc.referenced_object_id, fc.referenced_column_id) = 'RequestID'
  `);
  if (fks.recordset.length === 0) {
    console.log("  (none found)");
  } else {
    fks.recordset.forEach(fk => {
      console.log(`  ${fk.ParentSchema}.${fk.ParentTable}.${fk.ParentColumn} -> ${fk.ReferencedSchema}.${fk.ReferencedTable}.${fk.ReferencedColumn} (${fk.ForeignKeyName})`);
    });
  }
  
  // 5. Check portal_request_id column
  console.log("\n5. portal_request_id Column:");
  const portalIdCol = await pool.request().query(`
    SELECT 
      COLUMN_NAME,
      DATA_TYPE,
      IS_NULLABLE,
      COLUMN_DEFAULT
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'gk' 
      AND TABLE_NAME = 'BadgeRequest'
      AND COLUMN_NAME = 'portal_request_id'
  `);
  if (portalIdCol.recordset.length > 0) {
    console.log(JSON.stringify(portalIdCol.recordset[0], null, 2));
    
    // Check data distribution
    const portalIdStats = await pool.request().query(`
      SELECT 
        COUNT(*) as total_records,
        COUNT(portal_request_id) as records_with_portal_id,
        COUNT(*) - COUNT(portal_request_id) as records_without_portal_id
      FROM gk.BadgeRequest
    `);
    console.log("\nportal_request_id Data Distribution:");
    console.log(JSON.stringify(portalIdStats.recordset[0], null, 2));
  } else {
    console.log("  (column not found)");
  }
  
  // 6. Sample data mapping
  console.log("\n6. Sample RequestID to portal_request_id Mapping:");
  const sampleMapping = await pool.request().query(`
    SELECT TOP 10
      RequestID,
      portal_request_id,
      CASE 
        WHEN RequestID = portal_request_id THEN 'Match'
        WHEN portal_request_id IS NULL THEN 'NULL'
        ELSE 'Different'
      END AS mapping_status
    FROM gk.BadgeRequest
    ORDER BY RequestID
  `);
  console.table(sampleMapping.recordset);
  
  await pool.close();
})().catch(e => {
  console.error('Error:', e.message);
  console.error(e);
  process.exit(1);
});

