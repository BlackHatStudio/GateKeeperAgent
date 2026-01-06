-- Verify Approver table structure matches SQL Server gk.Approver
-- Run this against the GateKeeperPortalV2 Postgres database

-- Check if table exists
SELECT 
    CASE 
        WHEN EXISTS (
            SELECT 1 FROM information_schema.tables 
            WHERE table_schema = 'public' AND table_name = 'Approver'
        ) THEN 'Table EXISTS'
        ELSE 'Table DOES NOT EXIST'
    END AS table_status;

-- Check table structure
SELECT 
    column_name,
    data_type,
    character_maximum_length,
    is_nullable,
    column_default
FROM information_schema.columns
WHERE table_schema = 'public' 
    AND table_name = 'Approver'
ORDER BY ordinal_position;

-- Check primary key constraint
SELECT 
    tc.constraint_name,
    tc.constraint_type,
    kcu.column_name,
    kcu.ordinal_position
FROM information_schema.table_constraints tc
JOIN information_schema.key_column_usage kcu 
    ON tc.constraint_name = kcu.constraint_name
WHERE tc.table_schema = 'public' 
    AND tc.table_name = 'Approver'
    AND tc.constraint_type = 'PRIMARY KEY'
ORDER BY kcu.ordinal_position;

-- Check indexes
SELECT 
    indexname,
    indexdef
FROM pg_indexes
WHERE schemaname = 'public' 
    AND tablename = 'Approver';

-- Count records (if any)
SELECT COUNT(*) AS record_count FROM public."Approver";

