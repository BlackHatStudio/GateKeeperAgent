require("dotenv").config();
const { Pool } = require("pg");

(async () => {
  const pool = new Pool({
    connectionString: process.env.PG_CONNECTION_STRING,
    ssl: { rejectUnauthorized: false },
    max: 10,
    connectionTimeoutMillis: 15000,
  });

  // Show active queries + wait events so we can see blocking/long-running work
  const r = await pool.query(`
    select
      pid,
      usename,
      state,
      wait_event_type,
      wait_event,
      now() - query_start as running_for,
      left(query, 120) as query
    from pg_stat_activity
    where datname = current_database()
      and pid <> pg_backend_pid()
    order by query_start asc nulls last
  `);

  console.table(r.rows);
  await pool.end();
})().catch(e => { console.error(e); process.exit(1); });
