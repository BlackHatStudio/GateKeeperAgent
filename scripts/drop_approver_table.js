// Script to drop the PostgreSQL public.Approver table
// Run with: node scripts/drop_approver_table.js

const { Client } = require('pg');
require('dotenv').config();

async function dropApproverTable() {
    const connectionString = process.env.PG_CONNECTION_STRING;
    
    if (!connectionString) {
        console.error('ERROR: PG_CONNECTION_STRING not found in .env file');
        process.exit(1);
    }

    console.log('Connecting to PostgreSQL...');
    const client = new Client({
        connectionString: connectionString
    });

    try {
        await client.connect();
        console.log('✅ Connected to PostgreSQL');

        console.log('\n📋 Dropping Approver table...');
        console.log('⚠️  WARNING: This will DROP the existing Approver table!');
        
        await client.query('DROP TABLE IF EXISTS public."Approver" CASCADE');
        
        console.log('✅ Approver table dropped successfully!');

        // Verify table is gone
        const checkResult = await client.query(`
            SELECT EXISTS (
                SELECT 1 FROM information_schema.tables 
                WHERE table_schema = 'public' AND table_name = 'Approver'
            ) AS table_exists
        `);

        if (!checkResult.rows[0].table_exists) {
            console.log('✅ Verified: Approver table no longer exists');
        } else {
            console.log('⚠️  WARNING: Table still exists (may be case-sensitive issue)');
        }

    } catch (error) {
        console.error('\n❌ ERROR:', error.message);
        console.error(error.stack);
        process.exit(1);
    } finally {
        await client.end();
    }
}

dropApproverTable();

