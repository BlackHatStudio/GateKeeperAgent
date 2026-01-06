// Script to rebuild the PostgreSQL public.Approver table
// Run with: node scripts/rebuild_approver_table.js

const { Client } = require('pg');
const fs = require('fs');
const path = require('path');
require('dotenv').config();

async function rebuildApproverTable() {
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

        // Read the SQL script
        const sqlPath = path.join(__dirname, '..', 'sql', 'recreate_approver_table.sql');
        const sql = fs.readFileSync(sqlPath, 'utf8');

        console.log('\n📋 Executing SQL script to rebuild Approver table...');
        console.log('⚠️  WARNING: This will DROP the existing Approver table and recreate it!');
        
        // Execute the SQL script
        await client.query(sql);
        
        console.log('✅ Approver table rebuilt successfully!');

        // Verify the table structure
        console.log('\n🔍 Verifying table structure...');
        const structureResult = await client.query(`
            SELECT 
                column_name,
                data_type,
                character_maximum_length,
                is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public' 
                AND table_name = 'Approver'
            ORDER BY ordinal_position
        `);

        console.log('\n📊 Table Structure:');
        console.table(structureResult.rows);

        // Check primary key
        const pkResult = await client.query(`
            SELECT 
                tc.constraint_name,
                kcu.column_name
            FROM information_schema.table_constraints tc
            JOIN information_schema.key_column_usage kcu 
                ON tc.constraint_name = kcu.constraint_name
            WHERE tc.table_schema = 'public' 
                AND tc.table_name = 'Approver'
                AND tc.constraint_type = 'PRIMARY KEY'
        `);

        console.log('\n🔑 Primary Key:');
        pkResult.rows.forEach(row => {
            console.log(`  - ${row.column_name} (${row.constraint_name})`);
        });

        // Verify ApproverID is bigint
        const approverIdCol = structureResult.rows.find(r => r.column_name === 'ApproverID');
        if (approverIdCol) {
            if (approverIdCol.data_type === 'bigint') {
                console.log('\n✅ ApproverID is correctly set to bigint');
            } else {
                console.log(`\n❌ ERROR: ApproverID is ${approverIdCol.data_type}, expected bigint`);
            }
        } else {
            console.log('\n❌ ERROR: ApproverID column not found');
        }

        // Verify FacilityID exists
        const facilityIdCol = structureResult.rows.find(r => r.column_name === 'FacilityID');
        if (facilityIdCol) {
            console.log('✅ FacilityID column exists');
        } else {
            console.log('❌ ERROR: FacilityID column not found');
        }

        console.log('\n✅ Table rebuild completed successfully!');
        console.log('You can now run the GateKeeperAgent sync service.');

    } catch (error) {
        console.error('\n❌ ERROR:', error.message);
        console.error(error.stack);
        process.exit(1);
    } finally {
        await client.end();
    }
}

rebuildApproverTable();

