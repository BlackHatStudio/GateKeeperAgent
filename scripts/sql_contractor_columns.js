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
    select c.name as columnName, t.name as dataType
    from sys.columns c
    join sys.types t on c.user_type_id = t.user_type_id
    join sys.tables tb on c.object_id = tb.object_id
    join sys.schemas s on tb.schema_id = s.schema_id
    where s.name = 'gk' and tb.name = 'Contractor'
    order by c.column_id;
  `;

  const r = await pool.request().query(q);
  console.table(r.recordset);

  await pool.close();
})().catch((e) => { console.error("SQL FAIL:", e.message); process.exit(1); });
