-- Fix Approver table structure to match SQL Server gk.Approver table
-- This script ensures ApproverID is bigint (not integer) and includes FacilityID column
-- Run this against the GateKeeperPortalV2 Postgres database

-- Step 1: Add FacilityID column if it doesn't exist
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_schema = 'public' 
        AND table_name = 'Approver' 
        AND column_name = 'FacilityID'
    ) THEN
        ALTER TABLE public."Approver" ADD COLUMN "FacilityID" integer NOT NULL DEFAULT 0;
        RAISE NOTICE 'Added FacilityID column to Approver table';
    END IF;
END $$;

-- Step 2: Change ApproverID from integer to bigint if needed
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_schema = 'public' 
        AND table_name = 'Approver' 
        AND column_name = 'ApproverID'
        AND data_type = 'integer'
    ) THEN
        -- First, drop any constraints that depend on ApproverID
        ALTER TABLE public."Approver" DROP CONSTRAINT IF EXISTS "Approver_pkey" CASCADE;
        
        -- Convert integer to bigint
        ALTER TABLE public."Approver" ALTER COLUMN "ApproverID" TYPE bigint USING "ApproverID"::bigint;
        
        -- Recreate primary key
        ALTER TABLE public."Approver" ADD CONSTRAINT "Approver_pkey" PRIMARY KEY ("ApproverID");
        
        RAISE NOTICE 'Converted ApproverID from integer to bigint';
    END IF;
END $$;

-- Step 3: Ensure all required columns exist with correct types
-- (This handles the case where table doesn't exist yet)
CREATE TABLE IF NOT EXISTS public."Approver" (
    "ApproverID"    bigint       NOT NULL PRIMARY KEY,
    "LastName"      text         NOT NULL,
    "FirstName"     text         NOT NULL,
    "Approver"      text,
    "Title"         text,
    "Department"    text,
    "Notes"         text,
    "ApproverEmail" text,
    "Status"        text,
    "CreatedAt"     timestamptz  NOT NULL DEFAULT now(),
    "UpdatedAt"     timestamptz  NOT NULL DEFAULT now(),
    "FacilityID"    integer      NOT NULL
);

-- Step 4: Create indexes for performance
CREATE INDEX IF NOT EXISTS idx_approver_facilityid ON public."Approver"("FacilityID");
CREATE INDEX IF NOT EXISTS idx_approver_status ON public."Approver"("Status");

-- Step 5: Add comments
COMMENT ON TABLE public."Approver" IS 'Approver table mirroring SQL Server gk.Approver - ApproverID is bigint from SQL Server, not auto-generated';
COMMENT ON COLUMN public."Approver"."ApproverID" IS 'Primary key from SQL Server gk.Approver table (bigint, not auto-generated)';
COMMENT ON COLUMN public."Approver"."FacilityID" IS 'Facility ID from SQL Server gk.Approver table';

