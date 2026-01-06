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

  const q = `
    select column_name, data_type
    from information_schema.columns
    where table_schema='public' and table_name='contractor'
    order by ordinal_position;
  `;
  const r = await c.query(q);
  console.table(r.rows);

  await c.end();
})().catch((e) => { console.error("FAIL:", e.message); process.exit(1); });
