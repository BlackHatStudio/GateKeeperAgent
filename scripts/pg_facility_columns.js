require("dotenv").config();
const { Pool } = require("pg");

(async () => {
  const pool = new Pool({
    connectionString: process.env.PG_CONNECTION_STRING,
    ssl: { rejectUnauthorized: false },
    max: 1,
    connectionTimeoutMillis: 15000,
  });

  const r = await pool.query(`
    select column_name, data_type
    from information_schema.columns
    where table_schema='public' and table_name='facility'
    order by ordinal_position
  `);

  console.table(r.rows);
  await pool.end();
})().catch(e => {
  console.error(e);
  process.exit(1);
});
