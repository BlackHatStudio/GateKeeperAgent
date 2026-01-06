require("dotenv").config();
const { Client } = require("pg");
const { URL } = require("url");

(async () => {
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
  
  console.log("=== Postgres BadgeRequest Structure Investigation ===\n");
  
  // 1. Check RequestID column definition
  console.log("1. RequestID Column Definition:");
  const colDef = await pgClient.query(`
    SELECT 
      column_name,
      data_type,
      is_nullable,
      column_default,
      character_maximum_length,
      numeric_precision,
      numeric_scale
    FROM information_schema.columns
    WHERE table_schema = 'public' 
      AND table_name = 'BadgeRequest'
      AND column_name = 'RequestID'
  `);
  console.log(JSON.stringify(colDef.rows[0], null, 2));
  
  // Check if RequestID uses a sequence
  const sequenceCheck = await pgClient.query(`
    SELECT 
      column_name,
      column_default
    FROM information_schema.columns
    WHERE table_schema = 'public' 
      AND table_name = 'BadgeRequest'
      AND column_name = 'RequestID'
      AND column_default LIKE 'nextval%'
  `);
  if (sequenceCheck.rows.length > 0) {
    console.log("\nSequence Information:");
    console.log(`  Default: ${sequenceCheck.rows[0].column_default}`);
    
    // Extract sequence name and get its current value
    const seqMatch = sequenceCheck.rows[0].column_default.match(/nextval\('([^']+)'/);
    if (seqMatch) {
      const seqName = seqMatch[1];
      const seqValue = await pgClient.query(`SELECT last_value FROM ${seqName}`);
      console.log(`  Sequence: ${seqName}`);
      console.log(`  Last Value: ${seqValue.rows[0].last_value}`);
    }
  }
  
  // 2. Check constraints (PK, FK, etc.)
  console.log("\n2. Constraints:");
  const constraints = await pgClient.query(`
    SELECT 
      tc.constraint_name,
      tc.constraint_type,
      kcu.column_name
    FROM information_schema.table_constraints tc
    INNER JOIN information_schema.key_column_usage kcu
      ON tc.constraint_name = kcu.constraint_name
      AND tc.table_schema = kcu.table_schema
    WHERE tc.table_schema = 'public'
      AND tc.table_name = 'BadgeRequest'
      AND kcu.column_name = 'RequestID'
  `);
  constraints.rows.forEach(c => {
    console.log(`  ${c.constraint_type}: ${c.constraint_name} on ${c.column_name}`);
  });
  
  // 3. Check indexes
  console.log("\n3. Indexes on RequestID:");
  const indexes = await pgClient.query(`
    SELECT 
      i.indexname,
      i.indexdef,
      am.amname AS index_type
    FROM pg_indexes i
    INNER JOIN pg_class c ON c.relname = i.tablename
    INNER JOIN pg_index idx ON idx.indexrelid = (
      SELECT oid FROM pg_class WHERE relname = i.indexname
    )
    INNER JOIN pg_am am ON am.oid = (
      SELECT relam FROM pg_class WHERE relname = i.indexname
    )
    WHERE i.schemaname = 'public'
      AND i.tablename = 'BadgeRequest'
      AND i.indexdef LIKE '%RequestID%'
  `);
  if (indexes.rows.length === 0) {
    // Try simpler query
    const simpleIndexes = await pgClient.query(`
      SELECT 
        indexname,
        indexdef
      FROM pg_indexes
      WHERE schemaname = 'public'
        AND tablename = 'BadgeRequest'
        AND indexdef LIKE '%RequestID%'
    `);
    simpleIndexes.rows.forEach(idx => {
      console.log(`  ${idx.indexname}: ${idx.indexdef}`);
    });
  } else {
    indexes.rows.forEach(idx => {
      console.log(`  ${idx.indexname} (${idx.index_type}): ${idx.indexdef}`);
    });
  }
  
  // 4. Check foreign keys referencing BadgeRequest.RequestID
  console.log("\n4. Foreign Keys Referencing BadgeRequest.RequestID:");
  const fks = await pgClient.query(`
    SELECT
      tc.constraint_name,
      tc.table_schema AS parent_schema,
      tc.table_name AS parent_table,
      kcu.column_name AS parent_column,
      ccu.table_schema AS referenced_schema,
      ccu.table_name AS referenced_table,
      ccu.column_name AS referenced_column
    FROM information_schema.table_constraints tc
    INNER JOIN information_schema.key_column_usage kcu
      ON tc.constraint_name = kcu.constraint_name
    INNER JOIN information_schema.constraint_column_usage ccu
      ON ccu.constraint_name = tc.constraint_name
    WHERE tc.constraint_type = 'FOREIGN KEY'
      AND ccu.table_schema = 'public'
      AND ccu.table_name = 'BadgeRequest'
      AND ccu.column_name = 'RequestID'
  `);
  if (fks.rows.length === 0) {
    console.log("  (none found)");
  } else {
    fks.rows.forEach(fk => {
      console.log(`  ${fk.parent_schema}.${fk.parent_table}.${fk.parent_column} -> ${fk.referenced_schema}.${fk.referenced_table}.${fk.referenced_column} (${fk.constraint_name})`);
    });
  }
  
  // 5. Check internal_request_id column
  console.log("\n5. internal_request_id Column:");
  const internalIdCol = await pgClient.query(`
    SELECT 
      column_name,
      data_type,
      is_nullable,
      column_default
    FROM information_schema.columns
    WHERE table_schema = 'public' 
      AND table_name = 'BadgeRequest'
      AND column_name = 'internal_request_id'
  `);
  if (internalIdCol.rows.length > 0) {
    console.log(JSON.stringify(internalIdCol.rows[0], null, 2));
    
    // Check data distribution
    const internalIdStats = await pgClient.query(`
      SELECT 
        COUNT(*) as total_records,
        COUNT("internal_request_id") as records_with_internal_id,
        COUNT(*) - COUNT("internal_request_id") as records_without_internal_id
      FROM public."BadgeRequest"
    `);
    console.log("\ninternal_request_id Data Distribution:");
    console.log(JSON.stringify(internalIdStats.rows[0], null, 2));
  } else {
    console.log("  (column not found)");
  }
  
  // 6. Sample data mapping
  console.log("\n6. Sample RequestID to internal_request_id Mapping:");
  const sampleMapping = await pgClient.query(`
    SELECT 
      "RequestID",
      "internal_request_id",
      CASE 
        WHEN "RequestID" = "internal_request_id" THEN 'Match'
        WHEN "internal_request_id" IS NULL THEN 'NULL'
        ELSE 'Different'
      END AS mapping_status
    FROM public."BadgeRequest"
    ORDER BY "RequestID"
    LIMIT 10
  `);
  console.table(sampleMapping.rows);
  
  await pgClient.end();
})().catch(e => {
  console.error('Error:', e.message);
  console.error(e);
  process.exit(1);
});

