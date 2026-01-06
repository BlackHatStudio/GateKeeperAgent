require("dotenv").config();
const { Pool } = require("pg");

(async () => {
  const pool = new Pool({
    connectionString: process.env.PG_CONNECTION_STRING,
    ssl: { rejectUnauthorized: false },
    max: 1,
    connectionTimeoutMillis: 15000,
  });

  const t0 = Date.now();
  const r = await pool.query("select now()");
  console.log("CONNECTED:", r.rows[0]);
  console.log("Duration ms:", Date.now() - t0);

  await pool.end();
})().catch(e => {
  console.error("PG CONNECT FAIL:", e.message);
  process.exit(1);
});
