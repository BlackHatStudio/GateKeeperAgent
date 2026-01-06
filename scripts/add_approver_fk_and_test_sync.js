// Script to add foreign key constraint and verify Approver sync setup
// Run with: node scripts/add_approver_fk_and_test_sync.js

const { Client } = require('pg');
require('dotenv').config();

async function addForeignKeyAndVerify() {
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

        // Step 1: Check if BadgeRequest table exists
        console.log('\n📋 Step 1: Checking BadgeRequest table...');
        const tableCheck = await client.query(`
            SELECT EXISTS (
                SELECT 1 FROM information_schema.tables 
                WHERE table_schema = 'public' AND table_name = 'BadgeRequest'
            ) AS table_exists
        `);

        if (!tableCheck.rows[0].table_exists) {
            console.log('⚠️  WARNING: BadgeRequest table does not exist');
            console.log('   Foreign key cannot be added until BadgeRequest table is created.');
            await client.end();
            return;
        }

        console.log('✅ BadgeRequest table exists');

        // Step 2: Check current foreign key constraints
        console.log('\n📋 Step 2: Checking existing foreign key constraints...');
        const existingFK = await client.query(`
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
                AND tc.table_name = 'BadgeRequest'
                AND kcu.column_name = 'MotivaApproverID'
        `);

        if (existingFK.rows.length > 0) {
            console.log('Found existing foreign key:');
            existingFK.rows.forEach(fk => {
                console.log(`  - ${fk.constraint_name}: ${fk.column_name} -> ${fk.foreign_table_name}.${fk.foreign_column_name}`);
            });
            
            // Drop existing FK if it references wrong column
            const fk = existingFK.rows[0];
            if (fk.foreign_table_name !== 'Approver' || fk.foreign_column_name !== 'ApproverID') {
                console.log(`\n⚠️  Dropping incorrect foreign key: ${fk.constraint_name}`);
                await client.query(`ALTER TABLE public."BadgeRequest" DROP CONSTRAINT "${fk.constraint_name}"`);
            } else {
                console.log('\n✅ Foreign key already correctly references Approver.ApproverID');
                await client.end();
                return;
            }
        }

        // Step 3: Verify Approver table exists and has ApproverID column
        console.log('\n📋 Step 3: Verifying Approver table structure...');
        const approverCheck = await client.query(`
            SELECT column_name, data_type
            FROM information_schema.columns
            WHERE table_schema = 'public' 
                AND table_name = 'Approver'
                AND column_name = 'ApproverID'
        `);

        if (approverCheck.rows.length === 0) {
            console.log('❌ ERROR: Approver table does not have ApproverID column');
            await client.end();
            process.exit(1);
        }

        const approverIdType = approverCheck.rows[0].data_type;
        console.log(`✅ Approver table has ApproverID column (${approverIdType})`);

        // Step 4: Check MotivaApproverID column type
        console.log('\n📋 Step 4: Verifying MotivaApproverID column type...');
        const motivaApproverIdCheck = await client.query(`
            SELECT column_name, data_type
            FROM information_schema.columns
            WHERE table_schema = 'public' 
                AND table_name = 'BadgeRequest'
                AND column_name = 'MotivaApproverID'
        `);

        if (motivaApproverIdCheck.rows.length === 0) {
            console.log('❌ ERROR: BadgeRequest table does not have MotivaApproverID column');
            await client.end();
            process.exit(1);
        }

        const motivaApproverIdType = motivaApproverIdCheck.rows[0].data_type;
        console.log(`✅ BadgeRequest has MotivaApproverID column (${motivaApproverIdType})`);

        // Verify types match
        if (approverIdType !== motivaApproverIdType) {
            console.log(`⚠️  WARNING: Type mismatch - ApproverID is ${approverIdType}, MotivaApproverID is ${motivaApproverIdType}`);
        } else {
            console.log('✅ Column types match');
        }

        // Step 5: Add foreign key constraint
        console.log('\n📋 Step 5: Adding foreign key constraint...');
        try {
            await client.query(`
                ALTER TABLE public."BadgeRequest"
                ADD CONSTRAINT "FK_BadgeRequest_Approver" 
                FOREIGN KEY ("MotivaApproverID") 
                REFERENCES public."Approver"("ApproverID")
                ON DELETE SET NULL
                ON UPDATE CASCADE
            `);
            console.log('✅ Foreign key constraint added successfully!');
        } catch (error) {
            if (error.message.includes('already exists')) {
                console.log('✅ Foreign key constraint already exists');
            } else {
                throw error;
            }
        }

        // Step 6: Verify the constraint
        console.log('\n📋 Step 6: Verifying foreign key constraint...');
        const verifyFK = await client.query(`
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
                AND tc.table_name = 'BadgeRequest'
                AND kcu.column_name = 'MotivaApproverID'
        `);

        if (verifyFK.rows.length > 0) {
            const fk = verifyFK.rows[0];
            console.log('\n✅ Foreign Key Constraint Verified:');
            console.log(`   Constraint: ${fk.constraint_name}`);
            console.log(`   Column: ${fk.column_name}`);
            console.log(`   References: ${fk.foreign_table_name}.${fk.foreign_column_name}`);
        } else {
            console.log('❌ ERROR: Foreign key constraint not found after creation');
        }

        console.log('\n✅ Setup completed successfully!');
        console.log('The Approver sync should now work correctly.');

    } catch (error) {
        console.error('\n❌ ERROR:', error.message);
        console.error(error.stack);
        process.exit(1);
    } finally {
        await client.end();
    }
}

addForeignKeyAndVerify();

