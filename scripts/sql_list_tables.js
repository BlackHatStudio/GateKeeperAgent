require("dotenv").config();
const sql = require("mssql");

(async () => {
  const cfg = {
    server: process.env.DB_SERVER,
    port: Number(process.env.DB_PORT || 1433),
    database: process.env.DB_NAME,
    user: process.env.DB_USER,
    password: process.env.DB_PASSWORD,
    options: {
      encrypt: process.env.DB_ENCRYPT === "true",
      trustServerCertificate: process.env.DB_TRUST_SERVER_CERT === "true",
    },
  };

  const pool = await sql.connect(cfg);

  const q = `
    select s.name as schemaName, t.name as tableName
    from sys.tables t
    join sys.schemas s on s.schema_id = t.schema_id
    where t.name like '%Company%'
       or t.name like '%Contractor%'
       or t.name like '%Badge%Request%'
       or t.name like '%Approver%'
       or t.name like '%Facility%'
       or t.name like '%Access%'
       or t.name like '%Department%'
    order by s.name, t.name;
  `;

  const r = await pool.request().query(q);

  console.log("SQL TABLES:");
  console.table(r.recordset);

  await pool.close();
})().catch((e) => {
  console.error("SQL FAIL:", e.message);
  process.exit(1);
});
