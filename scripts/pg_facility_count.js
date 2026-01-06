require("dotenv").config();
const { Pool } = require("pg");

(async () => {
  const pool = new Pool({
    connectionString: process.env.PG_CONNECTION_STRING,
    ssl: { rejectUnauthorized: false },
    max: 1,
    connectionTimeoutMillis: 15000,
  });

  const r = await pool.query("select count(*)::int as n from public.facility");
  console.log("facility rows:", r.rows[0].n);

  await pool.end();
})().catch(e => {
  console.error("FACILITY FAIL:", e.message);
  process.exit(1);
});
