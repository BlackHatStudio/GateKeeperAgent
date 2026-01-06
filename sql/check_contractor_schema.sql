-- Diagnostic query to check the actual column names in the contractor table
-- Run this against your PostgreSQL database to see what company-related columns exist

SELECT 
    column_name,
    data_type,
    is_nullable,
    column_default
FROM information_schema.columns 
WHERE table_schema = 'public' 
AND table_name = 'contractor' 
AND (column_name LIKE '%company%' OR column_name LIKE '%Company%')
ORDER BY column_name;

-- Also check the company table to see what the primary key column is called
SELECT 
    column_name,
    data_type,
    is_nullable,
    column_default
FROM information_schema.columns 
WHERE table_schema = 'public' 
AND table_name = 'company' 
AND (column_name LIKE '%company%' OR column_name LIKE '%Company%' OR column_name LIKE '%id%' OR column_name LIKE '%ID%')
ORDER BY column_name;

-- Check foreign key constraints to see how contractor references company
SELECT
    tc.constraint_name,
    tc.table_name AS contractor_table,
    kcu.column_name AS contractor_column,
    ccu.table_name AS company_table,
    ccu.column_name AS company_column
FROM information_schema.table_constraints AS tc
JOIN information_schema.key_column_usage AS kcu
    ON tc.constraint_name = kcu.constraint_name
    AND tc.table_schema = kcu.table_schema
JOIN information_schema.constraint_column_usage AS ccu
    ON ccu.constraint_name = tc.constraint_name
    AND ccu.table_schema = tc.table_schema
WHERE tc.constraint_type = 'FOREIGN KEY'
AND tc.table_name = 'contractor'
AND ccu.table_name = 'company';
