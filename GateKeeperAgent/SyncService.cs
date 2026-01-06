using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GateKeeperAgent
{
    public class SyncService : BackgroundService
    {
        private readonly ILogger<SyncService> _logger;
        private readonly SqlServerRepository _sql;
        private readonly PostgresRepository _pg;
        private readonly IConfiguration _config;

        public SyncService(
            ILogger<SyncService> logger,
            SqlServerRepository sql,
            PostgresRepository pg,
            IConfiguration config)
        {
            _logger = logger;
            _sql = sql;
            _pg = pg;
            _config = config;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:30", message = "ExecuteAsync entry", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            var loop = bool.TryParse(_config["Sync:Loop"], out var l) && l;
            var intervalSeconds = int.TryParse(_config["Sync:IntervalSeconds"], out var s) ? s : 300;

            // Test connections first
            _logger.LogInformation("Testing database connections...");
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:37", message = "Before GetConnectionInfo calls", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            try
            {
                _logger.LogInformation("SQL Server connection info: {Info}", _sql.GetConnectionInfo());
            }
            catch (Exception ex)
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:40", message = "Exception in SQL GetConnectionInfo", data = new { message = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(200, ex.StackTrace?.Length ?? 0)) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                _logger.LogError(ex, "Error getting SQL Server connection info");
            }
            
            try
            {
                _logger.LogInformation("PostgreSQL connection info: {Info}", _pg.GetConnectionInfo());
            }
            catch (Exception ex)
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:45", message = "Exception in PG GetConnectionInfo", data = new { message = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(200, ex.StackTrace?.Length ?? 0)) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                _logger.LogError(ex, "Error getting PostgreSQL connection info");
            }

            try
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:60", message = "Before connection tests", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                
                var sqlConnected = await _sql.TestConnectionAsync();
                _logger.LogInformation("SQL Server connection test: {Status}", sqlConnected ? "SUCCESS" : "FAILED");
                
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:65", message = "SQL connection test result", data = new { sqlConnected = sqlConnected }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                
                var pgConnected = await _pg.TestConnectionAsync();
                _logger.LogInformation("PostgreSQL connection test: {Status}", pgConnected ? "SUCCESS" : "FAILED");

                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:70", message = "PG connection test result", data = new { pgConnected = pgConnected }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion

                if (!sqlConnected)
                {
                    _logger.LogError("Cannot proceed - SQL Server connection failed");
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:75", message = "Exiting due to SQL connection failure", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    return;
                }

                if (!pgConnected)
                {
                    _logger.LogError("Cannot proceed - PostgreSQL connection failed");
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:82", message = "Exiting due to PG connection failure", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    return;
                }
                
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:88", message = "Both connections successful, proceeding to sync loop", data = new { loop = loop, intervalSeconds = intervalSeconds }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
            }
            catch (Exception ex)
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:92", message = "Exception in connection tests", data = new { message = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(300, ex.StackTrace?.Length ?? 0)) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                _logger.LogError(ex, "Error testing database connections");
                return;
            }

            do
            {
                try
                {
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H6", location = "SyncService.cs:100", message = "Sync cycle starting", data = new { loop = loop }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    
                    _logger.LogInformation("Sync cycle started at {Time}", DateTime.UtcNow);

                    // Sync lookup tables - wrap in try-catch so Approver sync can still run if this fails
                    try
                    {
                        await SyncLookupTablesAsync();
                    }
                    catch (Exception ex)
                    {
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H8", location = "SyncService.cs:131", message = "Exception in SyncLookupTablesAsync - continuing to Approver sync", data = new { error = ex.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        _logger.LogError(ex, "Error syncing lookup tables - continuing with Approver sync");
                        // Don't re-throw - allow Approver sync to run
                    }
                    
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H8", location = "SyncService.cs:135", message = "After SyncLookupTablesAsync, before SyncApproversAsync", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    
                    // Sync Approvers - independent of lookup tables sync
                    try
                    {
                        await SyncApproversAsync();
                    }
                    catch (Exception ex)
                    {
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "SyncService.cs:145", message = "Exception in SyncApproversAsync", data = new { error = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(1000, ex.StackTrace?.Length ?? 0)), innerException = ex.InnerException?.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        _logger.LogError(ex, "Error syncing approvers");
                        // Don't re-throw - allow other syncs to continue
                    }
                    
                    // Portal user sync disabled per user request
                    // Sync site users - DISABLED
                    // try
                    // {
                    //     await SyncSiteUsersToPortalAsync();
                    // }
                    // catch (Exception ex)
                    // {
                    //     _logger.LogError(ex, "Error syncing site users to portal - continuing with job request sync");
                    //     // Don't re-throw - allow job request sync to run
                    // }
                    
                    // Sync portal users to SQL - DISABLED
                    // try
                    // {
                    //     await SyncPortalUsersToSqlAsync();
                    // }
                    // catch (Exception ex)
                    // {
                    //     _logger.LogError(ex, "Error syncing portal users to SQL - continuing with job request sync");
                    //     // Don't re-throw - allow job request sync to run
                    // }
                    
                    // Sync job requests from PostgreSQL to SQL Server - CRITICAL: must run even if other syncs fail
                    try
                    {
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H14", location = "SyncService.cs:185", message = "About to call SyncJobRequestsToSqlAsync", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        
                        await SyncBadgeRequestsToSqlAsync();
                        
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H14", location = "SyncService.cs:192", message = "SyncJobRequestsToSqlAsync completed successfully", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                    }
                    catch (Exception ex)
                    {
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H14", location = "SyncService.cs:197", message = "Exception in SyncJobRequestsToSqlAsync", data = new { error = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(1000, ex.StackTrace?.Length ?? 0)), innerException = ex.InnerException?.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        _logger.LogError(ex, "Error syncing job requests to SQL");
                        // Don't re-throw - allow status sync to run
                    }
                    
                    // Sync job requests reverse (SQL Server → PostgreSQL) - includes status sync
                    try
                    {
                        await SyncBadgeRequestsFromSqlAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error syncing job requests from SQL Server to PostgreSQL");
                        // Don't re-throw - allow contractor sync to run
                    }
                    
                    // Sync job request contractors reverse (SQL Server → PostgreSQL)
                    try
                    {
                        await SyncBadgeRequestContractorsFromSqlAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error syncing job request contractors from SQL Server to PostgreSQL");
                        // Don't re-throw
                    }

                    _logger.LogInformation("Sync cycle completed at {Time}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H6", location = "SyncService.cs:140", message = "Exception during sync cycle", data = new { error = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(1000, ex.StackTrace?.Length ?? 0)), innerException = ex.InnerException?.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    _logger.LogError(ex, "Error during sync cycle");
                }

                if (!loop) break;

                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);

            } while (!stoppingToken.IsCancellationRequested);
        }

        public async Task SyncLookupTablesAsync()
        {
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H8", location = "SyncService.cs:172", message = "SyncLookupTablesAsync started", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            _logger.LogInformation("Syncing lookup tables...");

            // CRITICAL: Sync companies FIRST before contractors (contractors have FK to companies)
            _logger.LogInformation("Fetching companies from SQL Server...");
            var companies = (await _sql.GetCompaniesAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} companies from SQL Server", companies.Count);
            _logger.LogInformation("Upserting companies to PostgreSQL...");
            await _pg.UpsertCompaniesAsync(companies);
            _logger.LogInformation("Companies upserted successfully");
            _logger.LogInformation("Deleting orphaned companies from PostgreSQL...");
            await _pg.DeleteOrphanedCompaniesAsync(companies.Select(c => (long)c.CompanyID));
            _logger.LogInformation("Orphaned companies cleanup completed");

            // Now sync contractors AFTER companies exist (contractors reference companies via companyID)
            _logger.LogInformation("Fetching contractors updated in the last 3 days from SQL Server...");
            var contractors = (await _sql.GetContractorsAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} contractors from SQL Server (updated in last 3 days)", contractors.Count);

            _logger.LogInformation("Upserting contractors to PostgreSQL...");
            await _pg.UpsertContractorsAsync(contractors);
            _logger.LogInformation("Contractors upserted successfully");

            // For orphan cleanup, we need ALL contractor IDs (not just recent ones)
            // Otherwise we'd delete contractors that exist but weren't updated recently
            _logger.LogInformation("Fetching all contractor IDs for orphan cleanup...");
            var allContractorIds = (await _sql.GetAllContractorIdsAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} total contractor IDs from SQL Server", allContractorIds.Count);
            
            _logger.LogInformation("Deleting orphaned contractors from PostgreSQL...");
            await _pg.DeleteOrphanedContractorsAsync(allContractorIds);
            _logger.LogInformation("Orphaned contractors cleanup completed");

            _logger.LogInformation("Fetching access types from SQL Server...");
            var accessTypes = (await _sql.GetAccessTypesAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} access types from SQL Server", accessTypes.Count);
            _logger.LogInformation("Upserting access types to PostgreSQL...");
            await _pg.UpsertAccessTypesAsync(accessTypes);
            _logger.LogInformation("Access types upserted successfully");
            _logger.LogInformation("Deleting orphaned access types from PostgreSQL...");
            await _pg.DeleteOrphanedAccessTypesAsync(accessTypes.Select(a => (long)a.AccessTypeID));
            _logger.LogInformation("Orphaned access types cleanup completed");

            _logger.LogInformation("Fetching gates from SQL Server...");
            var gates = (await _sql.GetGatesAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} gates from SQL Server", gates.Count);
            _logger.LogInformation("Upserting gates to PostgreSQL...");
            await _pg.UpsertGatesAsync(gates);
            _logger.LogInformation("Gates upserted successfully");
            _logger.LogInformation("Deleting orphaned gates from PostgreSQL...");
            await _pg.DeleteOrphanedGatesAsync(gates.Select(g => (long)g.GateID));
            _logger.LogInformation("Orphaned gates cleanup completed");

            _logger.LogInformation("Fetching facilities from SQL Server...");
            var facilities = (await _sql.GetFacilitiesAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} facilities from SQL Server", facilities.Count);
            _logger.LogInformation("Upserting facilities to PostgreSQL...");
            await _pg.UpsertFacilitiesAsync(facilities);
            _logger.LogInformation("Facilities upserted successfully");
            _logger.LogInformation("Deleting orphaned facilities from PostgreSQL...");
            await _pg.DeleteOrphanedFacilitiesAsync(facilities.Select(f => (long)f.FacilityID));
            _logger.LogInformation("Orphaned facilities cleanup completed");

            _logger.LogInformation("Fetching work departments from SQL Server...");
            var workDepts = (await _sql.GetWorkDepartmentsAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} work departments from SQL Server", workDepts.Count);
            _logger.LogInformation("Upserting work departments to PostgreSQL...");
            await _pg.UpsertWorkDepartmentsAsync(workDepts);
            _logger.LogInformation("Work departments upserted successfully");
            _logger.LogInformation("Deleting orphaned work departments from PostgreSQL...");
            await _pg.DeleteOrphanedWorkDepartmentsAsync(workDepts.Select(w => (long)w.WorkDepartmentID));
            _logger.LogInformation("Orphaned work departments cleanup completed");

            _logger.LogInformation("Fetching IS Net statuses from SQL Server...");
            var isNet = (await _sql.GetIsNetStatusesAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} IS Net statuses from SQL Server", isNet.Count);
            _logger.LogInformation("Upserting IS Net statuses to PostgreSQL...");
            await _pg.UpsertIsNetStatusesAsync(isNet);
            _logger.LogInformation("IS Net statuses upserted successfully");
            _logger.LogInformation("Deleting orphaned IS Net statuses from PostgreSQL...");
            await _pg.DeleteOrphanedIsNetStatusesAsync(isNet.Select(i => (long)i.IsNetStatusID));
            _logger.LogInformation("Orphaned IS Net statuses cleanup completed");
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H8", location = "SyncService.cs:247", message = "SyncLookupTablesAsync completed", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
        }

        public async Task SyncApproversAsync()
        {
            _logger.LogInformation("Syncing Approvers -> public.Approver...");

            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "SyncService.cs:229", message = "SyncApproversAsync started", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion

            _logger.LogInformation("Fetching approvers from SQL Server...");
            var approvers = (await _sql.GetApproversAsync()).ToList();
            _logger.LogInformation("Retrieved {Count} approvers from SQL Server", approvers.Count);

            // #region agent log
            try {
                var sampleApproverIds = approvers.Take(5).Select(a => new { ApproverID = a.ApproverID?.ToString(), ApproverIDType = a.ApproverID?.GetType().Name }).ToList();
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "SyncService.cs:235", message = "Approvers retrieved from SQL Server", data = new { count = approvers.Count, sampleApproverIds = sampleApproverIds }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n");
            } catch { }
            // #endregion

            _logger.LogInformation("Upserting approvers to PostgreSQL...");
            await _pg.UpsertApproversAsync(approvers);
            _logger.LogInformation("Approvers upserted successfully");

            _logger.LogInformation("Deleting orphaned approvers from PostgreSQL...");
            var approverIds = approvers.Select(a => (long)a.ApproverID).ToList();
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H5", location = "SyncService.cs:245", message = "Before DeleteOrphanedApproversAsync", data = new { approverIdsCount = approverIds.Count, sampleIds = approverIds.Take(5).ToList() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            await _pg.DeleteOrphanedApproversAsync(approverIds);
            _logger.LogInformation("Orphaned approvers cleanup completed");
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "SyncService.cs:250", message = "SyncApproversAsync completed", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
        }

        public async Task SyncSiteUsersToPortalAsync()
        {
            _logger.LogInformation("Syncing SiteUsers -> portal_user...");
            var siteUsers = await _sql.GetSiteUsersAsync();
            await _pg.UpsertPortalUsersFromSiteUsersAsync(siteUsers);
        }

        public async Task SyncPortalUsersToSqlAsync()
        {
            _logger.LogInformation("Syncing new portal users -> SiteUser...");
            var newPortalUsers = await _pg.GetPortalUsersWithoutSiteUserAsync();

            foreach (var pu in newPortalUsers)
            {
                long newSiteUserId = await _sql.InsertSiteUserAsync(
                    companyId: (long)pu.company_id,
                    firstName: (string?)pu.first_name ?? "",
                    lastName: (string?)pu.last_name ?? "",
                    email: (string?)pu.email ?? "",
                    phone: (string?)pu.phone ?? "",
                    isActive: (bool)pu.is_active
                );

                await _pg.UpdatePortalUserSiteUserIdAsync((long)pu.portal_user_id, newSiteUserId);
            }
        }

        public async Task SyncBadgeRequestsToSqlAsync()
        {
            _logger.LogInformation("Syncing job requests -> SQL (field-level unidirectional sync)...");
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "forward-sync", hypothesisId = "H33", location = "SyncService.cs:405", message = "SyncBadgeRequestsToSqlAsync started - field-level sync", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion

            // Get fields that sync PostgreSQL → SQL Server (excludes requestStatus)
            var fieldsToSync = BadgeRequestFieldMapping.GetPostgresToSqlServerFields().ToList();
            
            // Get ALL BadgeRequests from PostgreSQL
            var allBadgeRequests = await _pg.GetAllBadgeRequestsForSyncAsync();
            var allList = allBadgeRequests.ToList();
            
            _logger.LogInformation("Found {Count} BadgeRequests to sync (field-level: {FieldCount} fields)", allList.Count, fieldsToSync.Count);

            int insertedCount = 0;
            int updatedCount = 0;
            int skippedCount = 0;

            foreach (var jr in allList)
            {
                var portalJobRequestId = jr.portal_job_request_id?.ToString() ?? "unknown";
                var portalUserEmail = jr.portal_user_email?.ToString();
                
                // Look up SiteUser.SiteUserID from SQL Server by email
                long? siteUserId = null;
                if (!string.IsNullOrEmpty(portalUserEmail))
                {
                    siteUserId = await _sql.GetSiteUserIdByEmailAsync(portalUserEmail);
                }
                
                if (siteUserId == null)
                {
                    long jrId = (long)jr.portal_job_request_id;
                    _logger.LogWarning(
                        "JobRequest {JrId} has no matching SiteUser for email {Email}, skipping",
                        (object)jrId, (object?)portalUserEmail);
                    skippedCount++;
                    continue;
                }
                
                // Add site_user_id to the job request object
                var jrDict = (IDictionary<string, object>)jr;
                jrDict["submitted_by_site_user_id"] = siteUserId.Value;
                
                long pgRequestId = (long)jr.RequestID;
                
                // Check if BadgeRequest exists in SQL Server
                var sqlBadgeRequest = await _sql.GetBadgeRequestByRequestIdAsync(pgRequestId);
                
                // #region agent log
                try { 
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "forward-sync", hypothesisId = "H34", location = "SyncService.cs:440", message = "Checking if BadgeRequest exists in SQL Server", data = new { pgRequestID = pgRequestId, sqlBadgeRequestExists = sqlBadgeRequest != null, fieldsToSync = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                
                if (sqlBadgeRequest == null)
                {
                    // New record - INSERT (requestStatus will be hardcoded to 'pending' in InsertBadgeRequestAsync)
                    try
                    {
                        await _sql.InsertBadgeRequestAsync(jr);
                        insertedCount++;
                        
                        // #region agent log
                        try { 
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "forward-sync", hypothesisId = "H35", location = "SyncService.cs:450", message = "INSERT new BadgeRequest", data = new { pgRequestID = pgRequestId, note = "requestStatus hardcoded to 'pending' in SQL Server" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to insert BadgeRequest {RequestID} to SQL Server", (object)pgRequestId);
                        throw;
                    }
                }
                else
                {
                    // Existing record - UPDATE only fields that sync PostgreSQL → SQL Server
                    // No timestamp comparison - always sync these fields
                    try
                    {
                        await _sql.UpdateBadgeRequestFieldsFromPostgresAsync(jr, fieldsToSync);
                        updatedCount++;
                        
                        // #region agent log
                        try { 
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "forward-sync", hypothesisId = "H36", location = "SyncService.cs:480", message = "UPDATE completed - field-level sync", data = new { pgRequestID = pgRequestId, fieldsSynced = string.Join(", ", fieldsToSync), note = "requestStatus NOT synced (syncs SQL → PostgreSQL)" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to update BadgeRequest {RequestID} in SQL Server", (object)pgRequestId);
                        throw;
                    }
                }
                
                // Only sync contractors and mark as imported for NEW records (INSERT), not for UPDATEs
                // For UPDATEs, contractors are already synced and we don't need to mark as imported again
                if (sqlBadgeRequest == null)
                {
                    // New record - sync contractors and mark as imported
                    var lines = await _pg.GetJobRequestContractorsAsync((long)jr.portal_job_request_id);
                    foreach (var line in lines)
                    {
                        // Add dates from parent BadgeRequest to contractor line for SQL Server insert
                        var lineWithDates = new System.Dynamic.ExpandoObject() as IDictionary<string, object>;
                        foreach (var prop in (IDictionary<string, object>)line)
                        {
                            lineWithDates[prop.Key] = prop.Value;
                        }
                        // Add dates from parent BadgeRequest (JobStart, JobEnd)
                        lineWithDates["ContractorStartDate"] = jr.JobStart;
                        lineWithDates["ContractorEndDate"] = jr.JobEnd;
                        
                        var jrcId = await _sql.InsertBadgeRequestContractorAsync(pgRequestId, lineWithDates);

                        // Get gates for this contractor - BadgeRequest_Contractor has GateID column directly
                        var gates = await _pg.GetJobRequestContractorGatesAsync(
                            (long)line.id); // Use 'id' field from BadgeRequest_Contractor
                        foreach (var g in gates)
                        {
                            await _sql.InsertJobRequestContractorGateAsync(jrcId, g);
                        }
                    }

                    // Mark as imported (only for new records)
                    try
                    {
                        await _pg.MarkJobRequestImportedAsync(
                            (long)jr.portal_job_request_id,
                            pgRequestId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to mark job request {PortalId} as imported", (object)portalJobRequestId);
                        throw;
                    }
                }
            }
            
            _logger.LogInformation("Forward sync completed: {InsertedCount} inserted, {UpdatedCount} updated, {SkippedCount} skipped", insertedCount, updatedCount, skippedCount);
        }

        public async Task SyncJobRequestStatusToPortalAsync()
        {
            _logger.LogInformation("Syncing JobRequest status -> portal...");
            var jobRequests = await _sql.GetBadgeRequestsForStatusPushAsync();
            if (jobRequests.Any())
            {
                await _pg.UpdateJobRequestStatusFromSqlAsync(jobRequests);
            }
        }

        public async Task SyncBadgeRequestsFromSqlAsync()
        {
            _logger.LogInformation("Syncing requestStatus from SQL Server -> PostgreSQL (field-level unidirectional sync)...");
            
            // Get fields that sync SQL Server → PostgreSQL (only requestStatus)
            var fieldsToSync = BadgeRequestFieldMapping.GetSqlServerToPostgresFields().ToList();
            
            // Get BadgeRequests from SQL Server with only fields that sync SQL → PostgreSQL
            var sqlJobRequests = (await _sql.GetBadgeRequestFieldsForReverseSyncAsync(fieldsToSync)).ToList();
            _logger.LogInformation("Retrieved {Count} job requests from SQL Server for reverse sync (field-level: {FieldCount} fields)", sqlJobRequests.Count, fieldsToSync.Count);

            int syncedCount = 0;
            int skippedCount = 0;

            foreach (var sqlJr in sqlJobRequests)
            {
                try
                {
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H28", location = "SyncService.cs:620", message = "Processing BadgeRequest for reverse sync - field-level", data = new { sqlRequestID = sqlJr.RequestID?.ToString() ?? "null", sqlRequestStatus = sqlJr.requestStatus?.ToString() ?? "null", fieldsToSync = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // PostgreSQL RequestID maps directly to SQL Server RequestID
                    var pgBadgeRequest = await _pg.GetBadgeRequestByRequestIdAsync((long)sqlJr.RequestID);
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H29", location = "SyncService.cs:630", message = "PostgreSQL BadgeRequest lookup result", data = new { sqlRequestID = sqlJr.RequestID?.ToString() ?? "null", pgBadgeRequestFound = pgBadgeRequest != null, pgRequestStatus = pgBadgeRequest?.requestStatus?.ToString() ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    if (pgBadgeRequest == null)
                    {
                        // Not synced forward yet - skip reverse sync
                        _logger.LogDebug("Skipping BadgeRequest {RequestID} - not synced forward yet", (object)sqlJr.RequestID);
                        skippedCount++;
                        continue;
                    }
                    
                    // Always sync requestStatus from SQL Server to PostgreSQL (no timestamp comparison)
                    // This ensures UI reflects approval status after approvers act on requests in SQL Server
                    try
                    {
                        await _pg.UpdateBadgeRequestFieldsFromSqlAsync(sqlJr, fieldsToSync);
                        syncedCount++;
                        
                        // #region agent log
                        try { 
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H30", location = "SyncService.cs:645", message = "requestStatus sync completed - field-level", data = new { sqlRequestID = sqlJr.RequestID?.ToString() ?? "null", sqlRequestStatus = sqlJr.requestStatus?.ToString() ?? "null", fieldsSynced = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to sync requestStatus for BadgeRequest {RequestID} from SQL Server to PostgreSQL", (object)sqlJr.RequestID);
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error syncing BadgeRequest {RequestID} from SQL Server", (object)sqlJr.RequestID);
                    // Continue with next record
                }
            }
            
            _logger.LogInformation("Reverse sync completed: {SyncedCount} synced, {SkippedCount} skipped", syncedCount, skippedCount);
        }

        public async Task SyncBadgeRequestContractorsFromSqlAsync()
        {
            _logger.LogInformation("Syncing BadgeRequest_Contractor fields from SQL Server -> PostgreSQL (field-level unidirectional sync)...");
            
            // Get fields that sync SQL Server → PostgreSQL (processedDate, badgeProcessor, badgeAction)
            var fieldsToSync = BadgeRequestContractorFieldMapping.GetSqlServerToPostgresFields().ToList();
            
            // Get BadgeRequest_Contractor records from SQL Server with only fields that sync SQL → PostgreSQL
            var sqlContractors = (await _sql.GetBadgeRequestContractorFieldsForReverseSyncAsync(fieldsToSync)).ToList();
            _logger.LogInformation("Retrieved {Count} job request contractors from SQL Server for reverse sync (field-level: {FieldCount} fields)", sqlContractors.Count, fieldsToSync.Count);

            int syncedCount = 0;
            int skippedCount = 0;

            foreach (var sqlContractor in sqlContractors)
            {
                try
                {
                    // Find the PostgreSQL BadgeRequest_Contractor by id
                    // First find parent BadgeRequest by RequestID
                    var pgBadgeRequest = await _pg.GetBadgeRequestByRequestIdAsync((long)sqlContractor.RequestID);
                    
                    if (pgBadgeRequest == null)
                    {
                        // Parent BadgeRequest not synced forward yet - skip
                        _logger.LogDebug("Skipping BadgeRequest_Contractor {id} - parent BadgeRequest not synced forward yet", (object)sqlContractor.id);
                        skippedCount++;
                        continue;
                    }
                    
                    long portalJobRequestId = (long)pgBadgeRequest.RequestID;
                    
                    // Always sync fields from SQL Server to PostgreSQL (no timestamp comparison)
                    // These fields (processedDate, badgeProcessor, badgeAction) sync SQL → PostgreSQL only
                    try
                    {
                        await _pg.UpdateBadgeRequestContractorFieldsFromSqlAsync(sqlContractor, fieldsToSync);
                        syncedCount++;
                        
                        // #region agent log
                        try { 
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H45", location = "SyncService.cs:660", message = "BadgeRequest_Contractor field sync completed", data = new { sqlContractorID = sqlContractor.id?.ToString() ?? "null", fieldsSynced = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to sync BadgeRequest_Contractor {id} fields from SQL Server to PostgreSQL", (object)sqlContractor.id);
                        throw;
                    }
                    
                    // Sync gates for this contractor
                    var sqlGates = (await _sql.GetBadgeRequestContractorGatesForReverseSyncAsync()).ToList();
                    var contractorGates = sqlGates.Where(g => (long)g.id == (long)sqlContractor.id).ToList();
                    
                    foreach (var gate in contractorGates)
                    {
                        try
                        {
                            // Find the PostgreSQL BadgeRequest_Contractor by matching RequestID and ContractorID
                            // We need to get the contractor line ID from PostgreSQL
                            var pgContractors = await _pg.GetJobRequestContractorsAsync(portalJobRequestId);
                            var pgContractor = pgContractors.FirstOrDefault(c => (long)c.ContractorID == (long)sqlContractor.ContractorID);
                            
                            if (pgContractor != null)
                            {
                                await _pg.UpsertBadgeRequestContractorGateFromSqlAsync(gate, (long)pgContractor.id);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error syncing gate {GateID} for contractor {id}", (object)gate.GateID, (object)sqlContractor.id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error syncing BadgeRequest_Contractor {id} from SQL Server", (object)sqlContractor.id);
                    // Continue with next record
                }
            }
            
            _logger.LogInformation("Reverse contractor sync completed: {SyncedCount} synced, {SkippedCount} skipped", syncedCount, skippedCount);
        }
    }
}
