const { Client } = require('pg');
const fs = require('fs');
const path = require('path');

async function checkBadgeRequest61() {
    const configPath = path.join(__dirname, '..', 'GateKeeperAgent', 'appsettings.json');
    const config = JSON.parse(fs.readFileSync(configPath, 'utf8'));
    const pgConnStr = config.Postgres.ConnectionString;
    
    // Parse connection string
    let pgConfig = {};
    if (pgConnStr.startsWith('postgresql://')) {
        const url = new URL(pgConnStr);
        pgConfig = {
            host: url.hostname,
            port: parseInt(url.port) || 5432,
            database: url.pathname.slice(1),
            user: url.username,
            password: url.password,
            ssl: { rejectUnauthorized: false }
        };
    }
    
    const client = new Client(pgConfig);
    
    try {
        await client.connect();
        console.log('Connected to PostgreSQL\n');
        
        // Get columns
        const columnsResult = await client.query(`
            SELECT column_name, data_type, is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'BadgeRequest'
            ORDER BY ordinal_position
        `);
        
        console.log('=== BadgeRequest Table Columns ===');
        columnsResult.rows.forEach(col => {
            console.log(`  ${col.column_name}: ${col.data_type} ${col.is_nullable === 'NO' ? 'NOT NULL' : 'NULL'}`);
        });
        
        // Check for job request 61 - try different ID columns
        console.log('\n=== Checking for Request ID 61 ===');
        
        // Try RequestID
        const byRequestId = await client.query(`
            SELECT "RequestID", "sync_status", "submitted_by_portal_user_id"
            FROM "BadgeRequest"
            WHERE "RequestID" = 61
        `);
        
        if (byRequestId.rows.length > 0) {
            console.log('✅ Found by RequestID:');
            console.log(JSON.stringify(byRequestId.rows[0], null, 2));
        } else {
            console.log('❌ Not found by RequestID');
        }
        
        // Try portal_job_request_id if it exists
        const hasPortalJobRequestId = columnsResult.rows.some(c => c.column_name === 'portal_job_request_id');
        if (hasPortalJobRequestId) {
            const byPortalId = await client.query(`
                SELECT "RequestID", "portal_job_request_id", "sync_status", "submitted_by_portal_user_id"
                FROM "BadgeRequest"
                WHERE "portal_job_request_id" = 61
            `);
            
            if (byPortalId.rows.length > 0) {
                console.log('\n✅ Found by portal_job_request_id:');
                console.log(JSON.stringify(byPortalId.rows[0], null, 2));
            } else {
                console.log('\n❌ Not found by portal_job_request_id');
            }
        }
        
        // Get all records to see what IDs exist
        const allIds = await client.query(`
            SELECT "RequestID", "sync_status", "submitted_by_portal_user_id"
            FROM "BadgeRequest"
            ORDER BY "RequestID" DESC
            LIMIT 10
        `);
        
        console.log('\n=== Last 10 BadgeRequest Records ===');
        allIds.rows.forEach(row => {
            console.log(`  RequestID: ${row.RequestID}, sync_status: ${row.sync_status}, submitted_by_portal_user_id: ${row.submitted_by_portal_user_id}`);
        });
        
        // Check sync_status distribution
        const syncStatusCheck = await client.query(`
            SELECT "sync_status", COUNT(*) as count
            FROM "BadgeRequest"
            GROUP BY "sync_status"
        `);
        
        console.log('\n=== Sync Status Distribution ===');
        syncStatusCheck.rows.forEach(row => {
            console.log(`  ${row.sync_status || '(NULL)'}: ${row.count}`);
        });
        
        // Check pending requests with portal_user join
        const pendingCheck = await client.query(`
            SELECT br."RequestID", br."sync_status", br."submitted_by_portal_user_id",
                   pu."site_user_id", pu."portal_user_id"
            FROM "BadgeRequest" br
            LEFT JOIN "portal_user" pu ON pu."portal_user_id" = br."submitted_by_portal_user_id"
            WHERE br."sync_status" = 'Pending'
            ORDER BY br."RequestID" DESC
            LIMIT 10
        `);
        
        console.log('\n=== Pending BadgeRequests with Portal User Join ===');
        if (pendingCheck.rows.length === 0) {
            console.log('❌ No pending requests found');
        } else {
            pendingCheck.rows.forEach(row => {
                console.log(`  RequestID: ${row.RequestID}, sync_status: ${row.sync_status}, site_user_id: ${row.site_user_id || '(NULL)'}`);
            });
        }
        
        // Check specifically for RequestID 61 with portal_user join
        const request61WithUser = await client.query(`
            SELECT br."RequestID", br."sync_status", br."submitted_by_portal_user_id",
                   pu."site_user_id", pu."portal_user_id"
            FROM "BadgeRequest" br
            LEFT JOIN "portal_user" pu ON pu."portal_user_id" = br."submitted_by_portal_user_id"
            WHERE br."RequestID" = 61
        `);
        
        console.log('\n=== BadgeRequest 61 with Portal User Join ===');
        if (request61WithUser.rows.length === 0) {
            console.log('❌ Not found');
        } else {
            console.log(JSON.stringify(request61WithUser.rows[0], null, 2));
        }
        
    } catch (error) {
        console.error('Error:', error.message);
        console.error(error.stack);
    } finally {
        await client.end();
    }
}

checkBadgeRequest61().catch(console.error);

