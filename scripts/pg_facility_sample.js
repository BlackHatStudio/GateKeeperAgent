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
    select id, code, name, created_at, updated_at
    from public.facility
    order by id desc
    limit 10
  `);

  console.table(r.rows);
  await pool.end();
})().catch(e => { console.error(e); process.exit(1); });
