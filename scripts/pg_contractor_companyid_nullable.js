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
    select column_name, is_nullable, data_type
    from information_schema.columns
    where table_schema='public'
      and table_name='contractor'
      and column_name='companyid';
  `);

  console.table(r.rows);
  await c.end();
})().catch(e => { console.error("FAIL:", e.message); process.exit(1); });
