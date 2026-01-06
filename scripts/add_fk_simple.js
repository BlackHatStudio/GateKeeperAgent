// Simple script to add foreign key constraint
const { Client } = require('pg');
require('dotenv').config();

(async () => {
    const client = new Client({ connectionString: process.env.PG_CONNECTION_STRING });
    await client.connect();
    console.log('Connected to PostgreSQL');
    
    try {
        // First, drop existing constraint if it exists
        await client.query('ALTER TABLE public."BadgeRequest" DROP CONSTRAINT IF EXISTS "FK_BadgeRequest_Approver"');
        console.log('✅ Dropped existing constraint if it existed');
        
        // Set invalid MotivaApproverID values to NULL (values that don't exist in Approver table)
        const invalidCount = await client.query(`
            UPDATE public."BadgeRequest"
            SET "MotivaApproverID" = NULL
            WHERE "MotivaApproverID" IS NOT NULL
            AND "MotivaApproverID" NOT IN (SELECT "ApproverID" FROM public."Approver")
        `);
        console.log(`✅ Set ${invalidCount.rowCount} invalid MotivaApproverID values to NULL`);
        
        // Now add the foreign key constraint
        await client.query(`
            ALTER TABLE public."BadgeRequest"
            ADD CONSTRAINT "FK_BadgeRequest_Approver" 
            FOREIGN KEY ("MotivaApproverID") 
            REFERENCES public."Approver"("ApproverID")
            ON DELETE SET NULL
            ON UPDATE CASCADE
        `);
        console.log('✅ Foreign key constraint added successfully!');
        
        // Verify the constraint was created
        const verifyResult = await client.query(`
            SELECT 
                tc.constraint_name,
                tc.table_name,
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
                AND tc.table_name = 'BadgeRequest'
                AND kcu.column_name = 'MotivaApproverID'
        `);
        
        if (verifyResult.rows.length > 0) {
            console.log('\n🔑 Verified Foreign Key Constraint:');
            console.table(verifyResult.rows);
        }
    } catch (error) {
        if (error.message.includes('already exists')) {
            console.log('✅ Foreign key already exists');
        } else {
            console.error('❌ Error:', error.message);
            throw error;
        }
    }
    
    await client.end();
})();

