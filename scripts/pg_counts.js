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

  const tables = [
    "public.BadgeRequest",
    "public.BadgeRequest_Contractor",
    "public.company",
    "public.contractor",
    "public.work_department",
    "public.facility",
    "public.access_type",
    "public.approver",
  ];

  for (const t of tables) {
    try {
      const r = await c.query("select count(*)::int as n from " + t);
      console.log(t, r.rows[0].n);
    } catch (e) {
      console.log(t, "(missing or no access)");
    }
  }

  await c.end();
})().catch((e) => {
  console.error("FAIL:", e.message);
  process.exit(1);
});
