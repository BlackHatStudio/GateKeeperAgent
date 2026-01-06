const { Client } = require('pg');
const fs = require('fs');
const path = require('path');

async function checkPortalUserColumns() {
    const configPath = path.join(__dirname, '..', 'GateKeeperAgent', 'appsettings.json');
    const config = JSON.parse(fs.readFileSync(configPath, 'utf8'));
    const pgConnStr = config.Postgres.ConnectionString;
    const url = new URL(pgConnStr);
    const client = new Client({
        host: url.hostname,
        port: parseInt(url.port) || 5432,
        database: url.pathname.slice(1),
        user: url.username,
        password: url.password,
        ssl: { rejectUnauthorized: false }
    });
    
    try {
        await client.connect();
        console.log('Connected to PostgreSQL\n');
        
        // Get columns
        const columnsResult = await client.query(`
            SELECT column_name, data_type
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'portal_user'
            ORDER BY ordinal_position
        `);
        
        console.log('=== portal_user Table Columns ===');
        columnsResult.rows.forEach(col => {
            console.log(`  ${col.column_name}: ${col.data_type}`);
        });
        
        // Check for job request 61 and its portal_user
        const jobRequest61 = await client.query(`
            SELECT br."RequestID", br."submitted_by_user_id", br."synced_to_secure"
            FROM "BadgeRequest" br
            WHERE br."RequestID" = 61
        `);
        
        console.log('\n=== BadgeRequest 61 ===');
        if (jobRequest61.rows.length === 0) {
            console.log('❌ Not found');
        } else {
            console.log(JSON.stringify(jobRequest61.rows[0], null, 2));
            
            // Check the portal_user for this submitted_by_user_id
            if (jobRequest61.rows[0].submitted_by_user_id) {
                const portalUser = await client.query(`
                    SELECT *
                    FROM "portal_user"
                    WHERE "portal_user_id" = $1
                `, [jobRequest61.rows[0].submitted_by_user_id]);
                
                console.log('\n=== Portal User for BadgeRequest 61 ===');
                if (portalUser.rows.length === 0) {
                    console.log('❌ Portal user not found');
                } else {
                    console.log(JSON.stringify(portalUser.rows[0], null, 2));
                }
            }
        }
        
    } catch (error) {
        console.error('Error:', error.message);
        console.error(error.stack);
    } finally {
        await client.end();
    }
}

checkPortalUserColumns().catch(console.error);

