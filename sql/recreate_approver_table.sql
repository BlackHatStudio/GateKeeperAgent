-- Drop and recreate Approver table with exact structure matching SQL Server gk.Approver
-- ApproverID is bigint PRIMARY KEY from SQL Server (NOT auto-generated)
-- Run this against the GateKeeperPortalV2 Postgres database

-- Step 1: Drop existing Approver table (this will cascade to any foreign key constraints)
DROP TABLE IF EXISTS public."Approver" CASCADE;

-- Step 2: Create Approver table with exact structure matching SQL Server
CREATE TABLE public."Approver" (
    "ApproverID"    bigint       NOT NULL PRIMARY KEY,
    "LastName"      varchar(100) NOT NULL,
    "FirstName"     varchar(100) NOT NULL,
    "Approver"      varchar(202) NOT NULL,
    "Title"         varchar(100),
    "Department"    varchar(100),
    "Notes"         text,
    "ApproverEmail" varchar(255),
    "Status"        varchar(50),
    "CreatedAt"     timestamptz NOT NULL DEFAULT now(),
    "UpdatedAt"     timestamptz NOT NULL DEFAULT now(),
    "FacilityID"    integer      NOT NULL
);

-- Step 3: Create indexes for performance
CREATE INDEX idx_approver_facilityid ON public."Approver"("FacilityID");
CREATE INDEX idx_approver_status ON public."Approver"("Status");
CREATE INDEX idx_approver_lastname_firstname ON public."Approver"("LastName", "FirstName");

-- Step 4: Add comments
COMMENT ON TABLE public."Approver" IS 'Approver table mirroring SQL Server gk.Approver - ApproverID is bigint PRIMARY KEY from SQL Server, NOT auto-generated';
COMMENT ON COLUMN public."Approver"."ApproverID" IS 'Primary key from SQL Server gk.Approver table (bigint, NOT auto-generated - populated from SQL Server)';
COMMENT ON COLUMN public."Approver"."FacilityID" IS 'Facility ID from SQL Server gk.Approver table (integer, NOT NULL)';

