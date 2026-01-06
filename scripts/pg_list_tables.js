require("dotenv").config();
const { Client } = require("pg");
const { URL } = require("url");

(async () => {
  const u = new URL(process.env.PG_CONNECTION_STRING);
  const c = new Client({
    host: u.hostname,
    port: Number(u.port || 5432),
    database: u.pathname.replace("/", "") || "postgres",
    user: decodeURIComponent(u.username),
    password: decodeURIComponent(u.password),
    ssl: { rejectUnauthorized: false },
  });

  await c.connect();

  const r = await c.query(`
    select table_schema, table_name
    from information_schema.tables
    where table_type = 'BASE TABLE'
      and table_schema not in ('pg_catalog','information_schema')
    order by table_schema, table_name;
  `);

  console.log("TABLES:");
  for (const row of r.rows) console.log(`${row.table_schema}.${row.table_name}`);

  await c.end();
})().catch((e) => {
  console.error("FAIL:", e.message);
  process.exit(1);
});
