-- Create approver table for GateKeeper Agent sync
-- Run this in your Supabase SQL Editor

CREATE TABLE IF NOT EXISTS approver (
    approver_id BIGINT PRIMARY KEY,
    last_name TEXT,
    first_name TEXT,
    title TEXT,
    department TEXT,
    notes TEXT,
    approver_email TEXT,
    status TEXT,
    updated_at TIMESTAMPTZ DEFAULT NOW()
);

-- Create index on approver_id for faster lookups (already primary key, but explicit for clarity)
CREATE INDEX IF NOT EXISTS idx_approver_approver_id ON approver(approver_id);

-- Add comment
COMMENT ON TABLE approver IS 'Approver list synced from SQL Server GateKeeper database';

