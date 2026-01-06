-- ============================================================================
-- Unique Indexes for BadgeRequest Crosswalk IDs
-- ============================================================================
-- These indexes ensure uniqueness of crosswalk columns for bidirectional sync
-- DO NOT RUN - These are SQL snippets for reference only
-- ============================================================================

-- Postgres: Unique index on internal_request_id (allows NULL, but unique when not NULL)
CREATE UNIQUE INDEX IF NOT EXISTS uq_badgerequest_internal_request_id 
ON public."BadgeRequest"(internal_request_id) 
WHERE internal_request_id IS NOT NULL;

-- SQL Server: Unique filtered index on portal_request_id (allows NULL, but unique when not NULL)
CREATE UNIQUE NONCLUSTERED INDEX UX_BadgeRequest_portal_request_id 
ON gk.BadgeRequest(portal_request_id) 
WHERE portal_request_id IS NOT NULL;

