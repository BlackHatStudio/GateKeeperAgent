// Quick script to check Approver table count
const { Client } = require('pg');
require('dotenv').config();

(async () => {
    const client = new Client({ connectionString: process.env.PG_CONNECTION_STRING });
    await client.connect();
    
    const countResult = await client.query('SELECT COUNT(*) as count FROM public."Approver"');
    console.log('Approver count:', countResult.rows[0].count);
    
    const sampleResult = await client.query('SELECT "ApproverID", "LastName", "FirstName" FROM public."Approver" LIMIT 5');
    console.log('\nSample Approvers:');
    sampleResult.rows.forEach(r => {
        console.log(`  ID: ${r.ApproverID}, Name: ${r.FirstName} ${r.LastName}`);
    });
    
    await client.end();
})();

