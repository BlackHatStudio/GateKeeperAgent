-- Add foreign key constraint from BadgeRequest.MotivaApproverID to Approver.ApproverID
-- Run this against the GateKeeperPortalV2 Postgres database

-- First, drop the existing foreign key if it exists (in case it references wrong column)
ALTER TABLE public."BadgeRequest" 
    DROP CONSTRAINT IF EXISTS "FK_BadgeRequest_Approver";

-- Add the correct foreign key constraint
ALTER TABLE public."BadgeRequest"
    ADD CONSTRAINT "FK_BadgeRequest_Approver" 
    FOREIGN KEY ("MotivaApproverID") 
    REFERENCES public."Approver"("ApproverID")
    ON DELETE SET NULL
    ON UPDATE CASCADE;

-- Verify the constraint was created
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
    AND kcu.column_name = 'MotivaApproverID';

