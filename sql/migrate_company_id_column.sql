-- Migration script to rename companyid to company_id to match CSV specification
-- FIELD_MAPPING_EXCEL V2.csv specifies company_id (with underscore) for company table
-- This migration updates both company and contractor tables

-- Step 1: Rename company.companyid to company.company_id
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 
        FROM information_schema.columns 
        WHERE table_schema = 'public' 
        AND table_name = 'company' 
        AND column_name = 'companyid'
    ) THEN
        ALTER TABLE public.company RENAME COLUMN companyid TO company_id;
        RAISE NOTICE 'Renamed company.companyid to company.company_id';
    ELSE
        RAISE NOTICE 'Column company.companyid does not exist (may already be renamed)';
    END IF;
END $$;

-- Step 2: Rename contractor.companyid to contractor.company_id
-- This ensures the foreign key column matches the referenced company.company_id
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 
        FROM information_schema.columns 
        WHERE table_schema = 'public' 
        AND table_name = 'contractor' 
        AND column_name = 'companyid'
    ) THEN
        -- Drop existing foreign key constraint if it exists (it may be named differently)
        DO $$
        DECLARE
            fk_name text;
        BEGIN
            SELECT constraint_name INTO fk_name
            FROM information_schema.table_constraints
            WHERE table_schema = 'public'
            AND table_name = 'contractor'
            AND constraint_type = 'FOREIGN KEY'
            AND constraint_name LIKE '%company%';
            
            IF fk_name IS NOT NULL THEN
                EXECUTE 'ALTER TABLE public.contractor DROP CONSTRAINT IF EXISTS ' || quote_ident(fk_name);
                RAISE NOTICE 'Dropped foreign key constraint: %', fk_name;
            END IF;
        END $$;
        
        -- Rename the column
        ALTER TABLE public.contractor RENAME COLUMN companyid TO company_id;
        RAISE NOTICE 'Renamed contractor.companyid to contractor.company_id';
        
        -- Recreate foreign key constraint
        ALTER TABLE public.contractor 
        ADD CONSTRAINT contractor_company_id_fkey 
        FOREIGN KEY (company_id) 
        REFERENCES public.company(company_id);
        RAISE NOTICE 'Recreated foreign key constraint contractor_company_id_fkey';
    ELSE
        RAISE NOTICE 'Column contractor.companyid does not exist (may already be renamed)';
    END IF;
END $$;

-- Step 3: Update any indexes that reference the old column name
DO $$
BEGIN
    -- Check if there's an index on company.companyid and recreate it on company_id
    IF EXISTS (
        SELECT 1 
        FROM pg_indexes 
        WHERE schemaname = 'public' 
        AND tablename = 'company' 
        AND indexname LIKE '%companyid%'
    ) THEN
        -- Note: Index names will be automatically updated by PostgreSQL when column is renamed
        RAISE NOTICE 'Indexes referencing companyid will be automatically updated';
    END IF;
    
    -- Check if there's an index on contractor.companyid and recreate it on company_id
    IF EXISTS (
        SELECT 1 
        FROM pg_indexes 
        WHERE schemaname = 'public' 
        AND tablename = 'contractor' 
        AND indexname LIKE '%companyid%'
    ) THEN
        -- Note: Index names will be automatically updated by PostgreSQL when column is renamed
        RAISE NOTICE 'Indexes referencing contractor.companyid will be automatically updated';
    END IF;
END $$;

-- Verification query
SELECT 
    'company' as table_name,
    column_name,
    data_type
FROM information_schema.columns
WHERE table_schema = 'public' 
AND table_name = 'company'
AND column_name IN ('company_id', 'companyid')
UNION ALL
SELECT 
    'contractor' as table_name,
    column_name,
    data_type
FROM information_schema.columns
WHERE table_schema = 'public' 
AND table_name = 'contractor'
AND column_name IN ('company_id', 'companyid')
ORDER BY table_name, column_name;
