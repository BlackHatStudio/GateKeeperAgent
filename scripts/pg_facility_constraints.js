require("dotenv").config();
const { Pool } = require("pg");

(async () => {
  const pool = new Pool({
    connectionString: process.env.PG_CONNECTION_STRING,
    ssl: { rejectUnauthorized: false },
    max: 1,
    connectionTimeoutMillis: 15000,
  });

  const cols = await pool.query(`
    select column_name, is_nullable, data_type
    from information_schema.columns
    where table_schema='public' and table_name='facility'
    order by ordinal_position
  `);

  const nn = await pool.query(`
    select conname, pg_get_constraintdef(c.oid) as def
    from pg_constraint c
    join pg_class t on t.oid=c.conrelid
    join pg_namespace n on n.oid=t.relnamespace
    where n.nspname='public' and t.relname='facility'
  `);

  console.table(cols.rows);
  console.table(nn.rows);

  await pool.end();
})().catch(e => { console.error(e); process.exit(1); });
