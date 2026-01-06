const { Client } = require('pg');
const fs = require('fs');
const path = require('path');

async function checkJobRequestTable() {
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
    } else {
        // Parse key=value format
        pgConnStr.split(' ').forEach(pair => {
            const [key, value] = pair.split('=');
            if (key && value) {
                const cleanKey = key.toLowerCase().trim();
                const cleanValue = value.trim();
                if (cleanKey === 'host') pgConfig.host = cleanValue;
                else if (cleanKey === 'port') pgConfig.port = parseInt(cleanValue);
                else if (cleanKey === 'database' || cleanKey === 'dbname') pgConfig.database = cleanValue;
                else if (cleanKey === 'user' || cleanKey === 'user id') pgConfig.user = cleanValue;
                else if (cleanKey === 'password' || cleanKey === 'pwd') pgConfig.password = cleanValue;
            }
        });
    }
    
    const client = new Client(pgConfig);
    
    try {
        await client.connect();
        console.log('Connected to PostgreSQL');
        
        // Check what tables exist with similar names
        const tablesResult = await client.query(`
            SELECT table_name, table_schema
            FROM information_schema.tables
            WHERE table_name ILIKE '%job%request%'
               OR table_name ILIKE '%badge%request%'
            ORDER BY table_schema, table_name
        `);
        
        console.log('\n=== Tables matching "job_request" or "badge_request" ===');
        tablesResult.rows.forEach(row => {
            console.log(`Schema: ${row.table_schema}, Table: ${row.table_name}`);
        });
        
        // Check for job_request specifically (case-insensitive)
        const jobRequestTables = tablesResult.rows.filter(r => 
            r.table_name.toLowerCase() === 'job_request' || 
            r.table_name.toLowerCase() === 'badge_request'
        );
        
        if (jobRequestTables.length === 0) {
            console.log('\n❌ No job_request or badge_request table found!');
            
            // List all tables in public schema
            const allTables = await client.query(`
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'public'
                ORDER BY table_name
            `);
            console.log('\n=== All tables in public schema ===');
            allTables.rows.forEach(row => {
                console.log(`  - ${row.table_name}`);
            });
        } else {
            const tableName = jobRequestTables[0].table_name;
            const schema = jobRequestTables[0].table_schema;
            
            console.log(`\n=== Checking table: ${schema}.${tableName} ===`);
            
            // Get columns
            const columnsResult = await client.query(`
                SELECT column_name, data_type, is_nullable, column_default
                FROM information_schema.columns
                WHERE table_schema = $1 AND table_name = $2
                ORDER BY ordinal_position
            `, [schema, tableName]);
            
            console.log('\nColumns:');
            columnsResult.rows.forEach(col => {
                console.log(`  ${col.column_name}: ${col.data_type} ${col.is_nullable === 'NO' ? 'NOT NULL' : 'NULL'}`);
            });
            
            // Check for job request 61
            const jobRequest61 = await client.query(`
                SELECT *
                FROM ${schema}."${tableName}"
                WHERE portal_job_request_id = 61
                   OR id = 61
                   OR "portal_job_request_id" = 61
            `);
            
            console.log(`\n=== Job Request 61 ===`);
            if (jobRequest61.rows.length === 0) {
                console.log('❌ Job request 61 not found');
                
                // Try to find it with different column names
                const allColumns = columnsResult.rows.map(r => r.column_name);
                console.log(`\nAvailable columns: ${allColumns.join(', ')}`);
                
                // Try to find any record with id-like columns
                for (const col of allColumns.filter(c => c.toLowerCase().includes('id'))) {
                    try {
                        const testQuery = await client.query(`
                            SELECT ${col}, sync_status, submitted_by_portal_user_id
                            FROM ${schema}."${tableName}"
                            WHERE ${col} = 61
                            LIMIT 1
                        `);
                        if (testQuery.rows.length > 0) {
                            console.log(`\n✅ Found record with ${col} = 61:`);
                            console.log(JSON.stringify(testQuery.rows[0], null, 2));
                            break;
                        }
                    } catch (e) {
                        // Skip if column doesn't work
                    }
                }
            } else {
                console.log('✅ Found job request 61:');
                console.log(JSON.stringify(jobRequest61.rows[0], null, 2));
            }
            
            // Check sync_status values
            const syncStatusCheck = await client.query(`
                SELECT sync_status, COUNT(*) as count
                FROM ${schema}."${tableName}"
                GROUP BY sync_status
            `);
            
            console.log(`\n=== Sync Status Distribution ===`);
            syncStatusCheck.rows.forEach(row => {
                console.log(`  ${row.sync_status || '(NULL)'}: ${row.count}`);
            });
            
            // Check pending requests
            const pendingCheck = await client.query(`
                SELECT COUNT(*) as count
                FROM ${schema}."${tableName}"
                WHERE sync_status = 'Pending'
            `);
            
            console.log(`\n=== Pending Requests ===`);
            console.log(`  Count: ${pendingCheck.rows[0].count}`);
            
            // Check portal_user join
            const portalUserCheck = await client.query(`
                SELECT jr.portal_job_request_id, jr.sync_status, jr.submitted_by_portal_user_id,
                       pu.site_user_id, pu.portal_user_id
                FROM ${schema}."${tableName}" jr
                LEFT JOIN portal_user pu ON pu.portal_user_id = jr.submitted_by_portal_user_id
                WHERE jr.portal_job_request_id = 61
                   OR jr.id = 61
            `);
            
            console.log(`\n=== Job Request 61 with Portal User Join ===`);
            if (portalUserCheck.rows.length === 0) {
                console.log('❌ Not found');
            } else {
                portalUserCheck.rows.forEach(row => {
                    console.log(JSON.stringify(row, null, 2));
                });
            }
        }
        
    } catch (error) {
        console.error('Error:', error.message);
        console.error(error.stack);
    } finally {
        await client.end();
    }
}

checkJobRequestTable().catch(console.error);

