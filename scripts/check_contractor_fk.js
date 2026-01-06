// Script to check contractor table FK constraint
const { Client } = require('pg');
require('dotenv').config();

(async () => {
    const client = new Client({ connectionString: process.env.PG_CONNECTION_STRING });
    await client.connect();
    
    // Check contractor table structure
    console.log('📊 Contractor Table Structure:');
    const cols = await client.query(`
        SELECT column_name, data_type, is_nullable
        FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'contractor'
        ORDER BY ordinal_position
    `);
    console.table(cols.rows);
    
    // Check FK constraints on contractor table
    console.log('\n🔑 Foreign Key Constraints on contractor table:');
    const fks = await client.query(`
        SELECT 
            tc.constraint_name,
            kcu.column_name,
            ccu.table_name AS foreign_table_name,
            ccu.column_name AS foreign_column_name
        FROM information_schema.table_constraints AS tc
        JOIN information_schema.key_column_usage AS kcu
            ON tc.constraint_name = kcu.constraint_name
        JOIN information_schema.constraint_column_usage AS ccu
            ON ccu.constraint_name = tc.constraint_name
        WHERE tc.constraint_type = 'FOREIGN KEY'
            AND tc.table_schema = 'public'
            AND tc.table_name = 'contractor'
    `);
    console.table(fks.rows);
    
    // Check badge_status table if it exists
    if (fks.rows.some(fk => fk.foreign_table_name === 'badge_status')) {
        console.log('\n📋 badge_status table contents:');
        const badgeStatuses = await client.query('SELECT * FROM public.badge_status ORDER BY badge_status_id');
        console.table(badgeStatuses.rows);
        
        // Check what BadgeStatus values are in SQL Server contractors
        console.log('\n⚠️  Checking SQL Server contractor BadgeStatus values...');
        console.log('(This requires SQL Server connection - check manually)');
    }
    
    // Check sample contractor BadgeStatus values
    console.log('\n📋 Sample contractor BadgeStatus values in PostgreSQL:');
    const sample = await client.query(`
        SELECT contractorid, badgestatus 
        FROM public.contractor 
        WHERE badgestatus IS NOT NULL 
        LIMIT 10
    `);
    console.table(sample.rows);
    
    await client.end();
})();

