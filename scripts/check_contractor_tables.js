const { Client } = require('pg');
const fs = require('fs');
const path = require('path');

async function checkContractorTables() {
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
        
        // Find contractor-related tables
        const tables = await client.query(`
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND (table_name ILIKE '%contractor%' OR table_name ILIKE '%gate%')
            ORDER BY table_name
        `);
        
        console.log('=== Contractor/Gate Tables ===');
        tables.rows.forEach(row => {
            console.log(`  ${row.table_name}`);
        });
        
        // Check BadgeRequest_Contractor structure
        if (tables.rows.some(r => r.table_name === 'BadgeRequest_Contractor')) {
            const cols = await client.query(`
                SELECT column_name, data_type
                FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = 'BadgeRequest_Contractor'
                ORDER BY ordinal_position
            `);
            
            console.log('\n=== BadgeRequest_Contractor Columns ===');
            cols.rows.forEach(col => {
                console.log(`  ${col.column_name}: ${col.data_type}`);
            });
        }
        
    } catch (error) {
        console.error('Error:', error.message);
    } finally {
        await client.end();
    }
}

checkContractorTables().catch(console.error);

