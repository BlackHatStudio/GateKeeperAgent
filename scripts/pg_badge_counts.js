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

  const queries = [
    'select count(*)::int as n from public."BadgeRequest"',
    'select count(*)::int as n from public."BadgeRequest_Contractor"',
  ];

  for (const q of queries) {
    try {
      const r = await c.query(q);
      console.log(q, "=>", r.rows[0].n);
    } catch (e) {
      console.log(q, "=> FAIL:", e.message);
    }
  }

  await c.end();
})().catch((e) => {
  console.error("FAIL:", e.message);
  process.exit(1);
});
