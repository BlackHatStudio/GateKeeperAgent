using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Dapper;
using System.Data.SqlClient;

namespace GateKeeperAgent
{
    public class SqlServerRepository
    {
        private readonly SqlConfig _config;

        public SqlServerRepository(SqlConfig config)
        {
            _config = config;
        }

        private IDbConnection CreateConnection()
            => new SqlConnection(_config.ConnectionString);

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                using var conn = CreateConnection();
                conn.Open();
                var result = await conn.ExecuteScalarAsync<string>("SELECT @@VERSION");
                return !string.IsNullOrEmpty(result);
            }
            catch
            {
                return false;
            }
        }

        public string GetConnectionInfo()
        {
            try
            {
                var builder = new System.Data.SqlClient.SqlConnectionStringBuilder(_config.ConnectionString);
                return $"Server={builder.DataSource}, Database={builder.InitialCatalog}, User={builder.UserID ?? "Integrated Security"}";
            }
            catch
            {
                return "Unable to parse connection string";
            }
        }

        public async Task<IEnumerable<dynamic>> GetContractorsAsync()
        {
            using var conn = CreateConnection();
            // Only fetch contractors updated in the last 3 days
            // Check if UpdatedAt column exists, if not use CreatedAt or remove filter
            var threeDaysAgo = System.DateTime.UtcNow.AddDays(-3);
            
            // Try to query with UpdatedAt first, fall back if column doesn't exist
            try
            {
                return await conn.QueryAsync(@"
                    SELECT ContractorID, LastName, FirstName, BadgeNum, BadgeStatus,
                           BadgeType, companyID, BackgroundDate, ISTC_BasicDate, ISTC_PAMC09Date
                    FROM gk.Contractor
                    WHERE UpdatedAt >= @ThreeDaysAgo
                       OR CreatedAt >= @ThreeDaysAgo", 
                    new { ThreeDaysAgo = threeDaysAgo });
            }
            catch
            {
                // If UpdatedAt/CreatedAt columns don't exist, fall back to all contractors
                // (This shouldn't happen, but provides a safety fallback)
                return await conn.QueryAsync(@"
                    SELECT ContractorID, LastName, FirstName, BadgeNum, BadgeStatus,
                           BadgeType, companyID, BackgroundDate, ISTC_BasicDate, ISTC_PAMC09Date
                    FROM gk.Contractor");
            }
        }
        
        /// <summary>
        /// Get all contractor IDs for orphan cleanup (not filtered by date)
        /// </summary>
        public async Task<IEnumerable<long>> GetAllContractorIdsAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync<long>("SELECT ContractorID FROM gk.Contractor");
        }

        public async Task<IEnumerable<dynamic>> GetCompaniesAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT CompanyID, Name FROM gk.Company");
        }

        public async Task<IEnumerable<dynamic>> GetAccessTypesAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT AccessTypeID, Name FROM gk.AccessType");
        }

        public async Task<IEnumerable<dynamic>> GetGatesAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT GateID, Name FROM gk.Gate");
        }

        public async Task<IEnumerable<dynamic>> GetFacilitiesAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT FacilityID, Name FROM gk.Facility");
        }

        public async Task<IEnumerable<dynamic>> GetWorkDepartmentsAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT WorkDepartmentID, Name FROM gk.WorkDepartment");
        }

        public async Task<IEnumerable<dynamic>> GetIsNetStatusesAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync("SELECT IsNetStatusID, Color FROM gk.IsNetStatus");
        }

        public async Task<IEnumerable<dynamic>> GetSiteUsersAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync(@"
                SELECT SiteUserID, CompanyID, FirstName, LastName, Email, Phone, IsActive
                FROM gk.SiteUser");
        }

        public async Task<long?> GetSiteUserIdByEmailAsync(string email)
        {
            using var conn = CreateConnection();
            var result = await conn.QueryFirstOrDefaultAsync<long?>(@"
                SELECT SiteUserID
                FROM gk.SiteUser
                WHERE Email = @Email",
                new { Email = email });
            return result;
        }

        public async Task<long> InsertSiteUserAsync(
            long companyId,
            string firstName,
            string lastName,
            string email,
            string phone,
            bool isActive)
        {
            const string sql = @"
                INSERT INTO gk.SiteUser (CompanyID, FirstName, LastName, Email, Phone, IsActive)
                VALUES (@CompanyID, @FirstName, @LastName, @Email, @Phone, @IsActive);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            using var conn = CreateConnection();
            return await conn.ExecuteScalarAsync<long>(sql, new
            {
                CompanyID = companyId,
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                Phone = phone,
                IsActive = isActive
            });
        }

        /// <summary>
        /// Insert BadgeRequest from PostgreSQL into SQL Server gk.BadgeRequest
        /// Maps ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 124-146
        /// </summary>
        public async Task<long> InsertBadgeRequestAsync(dynamic br)
        {
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H25", location = "SqlServerRepository.cs:142", message = "InsertBadgeRequestAsync entry", data = new { pgRequestID = br.RequestID?.ToString() ?? "null", pgRequestIDType = br.RequestID?.GetType().Name ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            // PostgreSQL RequestID maps directly to SQL Server RequestID
            // SQL Server RequestID is NOT IDENTITY, so we can insert it directly
            long? pgRequestId = br.RequestID != null ? (long?)br.RequestID : null;
            
            if (pgRequestId == null)
            {
                throw new InvalidOperationException("PostgreSQL RequestID is required but was NULL. Cannot insert BadgeRequest without RequestID.");
            }
            
            const string sql = @"
                INSERT INTO gk.BadgeRequest
                (RequestID, MotivaApproverID, requestStatus, RequestType, JobStart, JobEnd, JobDescription, AfterHours,
                 ISNetStatus, WorkDepartment, companyID, SubContractor, created_at, updated_at, facilityID,
                 submitted_by_user_id, synced_to_portal, synced_to_portal_at,
                 last_modified_by, sync_version)
                VALUES
                (@RequestID, @MotivaApproverID, @requestStatus, @RequestType, @JobStart, @JobEnd, @JobDescription, @AfterHours,
                 @ISNetStatus, @WorkDepartment, @companyID, @SubContractor, @created_at, @updated_at, @facilityID,
                 @submitted_by_user_id, @synced_to_portal, @synced_to_portal_at,
                 @last_modified_by, @sync_version);
                SELECT @RequestID;";

            using var conn = CreateConnection();
            
            // Convert DateOnly to DateTime if needed
            System.DateTime? jobStart = ConvertToDateTime(br.JobStart);
            System.DateTime? jobEnd = ConvertToDateTime(br.JobEnd);
            System.DateTime? createdAt = ConvertToDateTime(br.created_at);
            System.DateTime? updatedAt = ConvertToDateTime(br.updated_at);
            System.DateTime? syncedToPortalAt = ConvertToDateTime(br.synced_to_secure_at);
            
            // Convert boolean synced_to_secure (PG) to bit synced_to_portal (SQL)
            bool? syncedToPortal = br.synced_to_secure != null ? (bool)br.synced_to_secure : (bool?)null;
            
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H26", location = "SqlServerRepository.cs:175", message = "Before INSERT - parameter values", data = new { pgRequestID = pgRequestId.Value, requestStatus = br.requestStatus?.ToString() ?? "null", facilityID = br.facilityID?.ToString() ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            var result = await conn.ExecuteScalarAsync<long>(sql, new
            {
                RequestID = (int)pgRequestId.Value, // PostgreSQL RequestID → SQL Server RequestID
                MotivaApproverID = br.MotivaApproverID != null ? (long?)br.MotivaApproverID : null,
                requestStatus = "pending", // Always hardcode 'pending' for new requests - do NOT read from PostgreSQL
                RequestType = (string?)br.RequestType?.ToString(),
                JobStart = jobStart,
                JobEnd = jobEnd,
                JobDescription = (string?)br.JobDescription?.ToString(),
                AfterHours = (string?)br.AfterHours?.ToString(),
                ISNetStatus = br.ISNetStatus != null ? (long?)br.ISNetStatus : null,
                WorkDepartment = br.WorkDepartment != null ? (long?)br.WorkDepartment : null,
                companyID = br.companyID != null ? (long?)br.companyID : null,
                SubContractor = (string?)br.SubContractor?.ToString(),
                created_at = createdAt ?? System.DateTime.UtcNow,
                updated_at = updatedAt ?? System.DateTime.UtcNow,
                facilityID = br.facilityID != null ? (long?)br.facilityID : null,
                submitted_by_user_id = br.submitted_by_user_id != null ? (int?)br.submitted_by_user_id : null,
                synced_to_portal = syncedToPortal,
                synced_to_portal_at = syncedToPortalAt,
                last_modified_by = (string?)br.last_modified_by?.ToString(),
                sync_version = br.sync_version != null ? (int?)br.sync_version : null
            });
            
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H27", location = "SqlServerRepository.cs:205", message = "After INSERT - SUCCESS", data = new { sqlRequestID = result, pgRequestID = pgRequestId.Value }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            return result;
        }
        
        private System.DateTime? ConvertToDateTime(object? value)
        {
            if (value == null) return null;
            if (value is System.DateOnly dateOnly) return dateOnly.ToDateTime(TimeOnly.MinValue);
            if (value is System.DateTime dt) return dt;
            if (System.DateTime.TryParse(value.ToString(), out var parsed)) return parsed;
            return null;
        }

        /// <summary>
        /// Insert BadgeRequest_Contractor from PostgreSQL into SQL Server gk.BadgeRequest_Contractor
        /// Maps ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 154-170
        /// </summary>
        public async Task<long> InsertBadgeRequestContractorAsync(long requestId, dynamic line)
        {
            // Exclude processedDate, badgeProcessor, badgeAction - these sync SQL → PostgreSQL, not the other direction
            const string sql = @"
                INSERT INTO gk.BadgeRequest_Contractor
                (RequestID, ContractorID, lastName, firstName, contractorname, AccessTypeID,
                 vehicle_type, vehicle_color, vehicle_license_plate, GateID, created_at, updated_at)
                VALUES
                (@RequestID, @ContractorID, @lastName, @firstName, @contractorname, @AccessTypeID,
                 @vehicle_type, @vehicle_color, @vehicle_license_plate, @GateID, @created_at, @updated_at);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            using var conn = CreateConnection();
            
            // Convert timestamps
            System.DateTime? createdAt = ConvertToDateTime(line.created_at);
            System.DateTime? updatedAt = ConvertToDateTime(line.updated_at);
            // Note: processedDate, badgeProcessor, badgeAction are NOT included - they sync SQL → PostgreSQL
            
            return await conn.ExecuteScalarAsync<long>(sql, new
            {
                RequestID = requestId,
                ContractorID = line.ContractorID != null ? (long?)line.ContractorID : null,
                lastName = (string?)line.lastName?.ToString(),
                firstName = (string?)line.firstName?.ToString(),
                contractorname = (string?)line.contractorname?.ToString(),
                AccessTypeID = line.AccessTypeID != null ? (long?)line.AccessTypeID : null,
                vehicle_type = (string?)line.vehicle_type?.ToString(),
                vehicle_color = (string?)line.vehicle_color?.ToString(),
                vehicle_license_plate = (string?)line.vehicle_license_plate?.ToString(),
                GateID = line.GateID != null ? (long?)line.GateID : null,
                created_at = createdAt ?? System.DateTime.UtcNow,
                updated_at = updatedAt ?? System.DateTime.UtcNow
                // Note: processedDate, badgeProcessor, badgeAction are NOT included - they sync SQL → PostgreSQL
            });
        }

        public async Task<long> InsertJobRequestContractorGateAsync(long jobRequestContractorId, dynamic pg)
        {
            const string sql = @"
                INSERT INTO gk.JobRequestContractorGate
                (JobRequestContractorID, GateID)
                VALUES (@JobRequestContractorID, @GateID);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            using var conn = CreateConnection();
            // Map from BadgeRequest_Contractor.GateID (returned as gate_id alias) or GateID field
            long gateId = pg.gate_id != null ? (long)pg.gate_id : (pg.GateID != null ? (long)pg.GateID : throw new ArgumentNullException("GateID"));
            return await conn.ExecuteScalarAsync<long>(sql, new
            {
                JobRequestContractorID = jobRequestContractorId,
                GateID = gateId
            });
        }

        /// <summary>
        /// Get BadgeRequests for status push - selects RequestID and requestStatus
        /// </summary>
        public async Task<IEnumerable<dynamic>> GetBadgeRequestsForStatusPushAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync(@"
                SELECT RequestID, requestStatus
                FROM gk.BadgeRequest");
        }

        /// <summary>
        /// Get BadgeRequests from SQL Server for reverse sync to PostgreSQL
        /// Selects ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 124-146
        /// </summary>
        public async Task<IEnumerable<dynamic>> GetBadgeRequestsForReverseSyncAsync()
        {
            using var conn = CreateConnection();
            var results = await conn.QueryAsync(@"
                SELECT 
                    RequestID,
                    MotivaApproverID,
                    requestStatus,
                    RequestType,
                    JobStart,
                    JobEnd,
                    JobDescription,
                    AfterHours,
                    ISNetStatus,
                    WorkDepartment,
                    companyID,
                    SubContractor,
                    created_at,
                    updated_at,
                    facilityID,
                    submitted_by_user_id,
                    synced_to_portal,
                    synced_to_portal_at,
                    internal_request_id,
                    last_modified_by,
                    sync_version
                FROM gk.BadgeRequest
                WHERE updated_at IS NOT NULL OR created_at IS NOT NULL");
            
            // #region agent log
            try {
                var resultsList = results.ToList();
                foreach (var result in resultsList.Take(5)) // Log first 5 for debugging
                {
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H4", location = "SqlServerRepository.cs:365", message = "GetBadgeRequestsForReverseSyncAsync - SQL Server requestStatus value", data = new { sqlRequestID = result.RequestID?.ToString() ?? "null", sqlRequestStatus = result.requestStatus?.ToString() ?? "null", sqlRequestStatusType = result.requestStatus?.GetType().Name ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                }
            } catch { }
            // #endregion
            
            return results;
        }

        /// <summary>
        /// Get BadgeRequest_Contractor records from SQL Server for reverse sync to PostgreSQL
        /// Selects ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 154-170
        /// </summary>
        public async Task<IEnumerable<dynamic>> GetBadgeRequestContractorsForReverseSyncAsync()
        {
            using var conn = CreateConnection();
            return await conn.QueryAsync(@"
                SELECT 
                    id,
                    RequestID,
                    ContractorID,
                    lastName,
                    firstName,
                    contractorname,
                    AccessTypeID,
                    vehicle_type,
                    vehicle_color,
                    vehicle_license_plate,
                    GateID,
                    created_at,
                    updated_at,
                    processedDate,
                    badgeProcessor,
                    badgeAction
                FROM gk.BadgeRequest_Contractor
                WHERE updated_at IS NOT NULL OR created_at IS NOT NULL");
        }

        /// <summary>
        /// Get BadgeRequest_Contractor gates for reverse sync
        /// Note: Gates are stored in BadgeRequest_Contractor.GateID field, not a separate table
        /// </summary>
        public async Task<IEnumerable<dynamic>> GetBadgeRequestContractorGatesForReverseSyncAsync()
        {
            using var conn = CreateConnection();
            // GateID is stored directly in BadgeRequest_Contractor table
            return await conn.QueryAsync(@"
                SELECT 
                    id,
                    RequestID,
                    GateID
                FROM gk.BadgeRequest_Contractor
                WHERE GateID IS NOT NULL");
        }
        
        /// <summary>
        /// Check if BadgeRequest exists by RequestID
        /// </summary>
        public async Task<bool> BadgeRequestExistsAsync(long requestId)
        {
            using var conn = CreateConnection();
            var count = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM gk.BadgeRequest WHERE RequestID = @RequestID",
                new { RequestID = requestId });
            return count > 0;
        }
        
        /// <summary>
        /// Get BadgeRequest by RequestID for timestamp comparison
        /// </summary>
        public async Task<dynamic> GetBadgeRequestByRequestIdAsync(long requestId)
        {
            using var conn = CreateConnection();
            return await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                SELECT RequestID, requestStatus, updated_at, created_at
                FROM gk.BadgeRequest
                WHERE RequestID = @RequestID",
                new { RequestID = requestId });
        }
        
        /// <summary>
        /// Update BadgeRequest in SQL Server (for bidirectional sync when PostgreSQL is newer)
        /// Maps ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 124-146
        /// </summary>
        public async Task UpdateBadgeRequestAsync(dynamic br)
        {
            // PostgreSQL RequestID maps directly to SQL Server RequestID
            long? pgRequestId = br.RequestID != null ? (long?)br.RequestID : null;
            
            if (pgRequestId == null)
            {
                throw new InvalidOperationException("PostgreSQL RequestID is required but was NULL. Cannot update BadgeRequest without RequestID.");
            }
            
            const string sql = @"
                UPDATE gk.BadgeRequest
                SET MotivaApproverID = @MotivaApproverID,
                    requestStatus = @requestStatus,
                    RequestType = @RequestType,
                    JobStart = @JobStart,
                    JobEnd = @JobEnd,
                    JobDescription = @JobDescription,
                    AfterHours = @AfterHours,
                    ISNetStatus = @ISNetStatus,
                    WorkDepartment = @WorkDepartment,
                    companyID = @companyID,
                    SubContractor = @SubContractor,
                    created_at = @created_at,
                    updated_at = @updated_at,
                    facilityID = @facilityID,
                    submitted_by_user_id = @submitted_by_user_id,
                    synced_to_portal = @synced_to_portal,
                    synced_to_portal_at = @synced_to_portal_at,
                    last_modified_by = @last_modified_by,
                    sync_version = @sync_version
                WHERE RequestID = @RequestID;";

            using var conn = CreateConnection();
            
            // Convert DateOnly to DateTime if needed
            System.DateTime? jobStart = ConvertToDateTime(br.JobStart);
            System.DateTime? jobEnd = ConvertToDateTime(br.JobEnd);
            System.DateTime? createdAt = ConvertToDateTime(br.created_at);
            System.DateTime? updatedAt = ConvertToDateTime(br.updated_at);
            System.DateTime? syncedToPortalAt = ConvertToDateTime(br.synced_to_secure_at);
            
            // Convert boolean synced_to_secure (PG) to bit synced_to_portal (SQL)
            bool? syncedToPortal = br.synced_to_secure != null ? (bool)br.synced_to_secure : (bool?)null;
            
            await conn.ExecuteAsync(sql, new
            {
                RequestID = (int)pgRequestId.Value,
                MotivaApproverID = br.MotivaApproverID != null ? (long?)br.MotivaApproverID : null,
                requestStatus = (string?)(br.requestStatus?.ToString() ?? "pending"),
                RequestType = (string?)br.RequestType?.ToString(),
                JobStart = jobStart,
                JobEnd = jobEnd,
                JobDescription = (string?)br.JobDescription?.ToString(),
                AfterHours = (string?)br.AfterHours?.ToString(),
                ISNetStatus = br.ISNetStatus != null ? (long?)br.ISNetStatus : null,
                WorkDepartment = br.WorkDepartment != null ? (long?)br.WorkDepartment : null,
                companyID = br.companyID != null ? (long?)br.companyID : null,
                SubContractor = (string?)br.SubContractor?.ToString(),
                created_at = createdAt ?? System.DateTime.UtcNow,
                updated_at = updatedAt ?? System.DateTime.UtcNow,
                facilityID = br.facilityID != null ? (long?)br.facilityID : null,
                submitted_by_user_id = br.submitted_by_user_id != null ? (int?)br.submitted_by_user_id : null,
                synced_to_portal = syncedToPortal,
                synced_to_portal_at = syncedToPortalAt,
                last_modified_by = (string?)br.last_modified_by?.ToString(),
                sync_version = br.sync_version != null ? (int?)br.sync_version : null
            });
        }

        /// <summary>
        /// Update only specific fields in BadgeRequest from PostgreSQL to SQL Server
        /// Used for field-level unidirectional sync
        /// </summary>
        public async Task UpdateBadgeRequestFieldsFromPostgresAsync(dynamic pgBr, System.Collections.Generic.IEnumerable<string> fieldsToSync)
        {
            using var conn = CreateConnection();
            
            var setClauses = new System.Collections.Generic.List<string>();
            var parameters = new System.Collections.Generic.Dictionary<string, object?>
            {
                { "RequestID", (int)(long)pgBr.RequestID }
            };

            // Build SET clauses dynamically based on fields to sync
            foreach (var fieldName in fieldsToSync)
            {
                switch (fieldName)
                {
                    case "RequestID":
                        // RequestID is used in WHERE clause, not SET
                        break;
                    case "MotivaApproverID":
                        setClauses.Add("MotivaApproverID = @MotivaApproverID");
                        parameters["MotivaApproverID"] = pgBr.MotivaApproverID != null ? (long?)pgBr.MotivaApproverID : null;
                        break;
                    case "RequestType":
                        setClauses.Add("RequestType = @RequestType");
                        parameters["RequestType"] = (string?)pgBr.RequestType?.ToString();
                        break;
                    case "JobStart":
                        var jobStart = ConvertToDateTime(pgBr.JobStart);
                        setClauses.Add("JobStart = @JobStart");
                        parameters["JobStart"] = jobStart;
                        break;
                    case "JobEnd":
                        var jobEnd = ConvertToDateTime(pgBr.JobEnd);
                        setClauses.Add("JobEnd = @JobEnd");
                        parameters["JobEnd"] = jobEnd;
                        break;
                    case "JobDescription":
                        setClauses.Add("JobDescription = @JobDescription");
                        parameters["JobDescription"] = (string?)pgBr.JobDescription?.ToString();
                        break;
                    case "AfterHours":
                        setClauses.Add("AfterHours = @AfterHours");
                        parameters["AfterHours"] = (string?)pgBr.AfterHours?.ToString();
                        break;
                    case "ISNetStatus":
                        setClauses.Add("ISNetStatus = @ISNetStatus");
                        parameters["ISNetStatus"] = pgBr.ISNetStatus != null ? (long?)pgBr.ISNetStatus : null;
                        break;
                    case "WorkDepartment":
                        setClauses.Add("WorkDepartment = @WorkDepartment");
                        parameters["WorkDepartment"] = pgBr.WorkDepartment != null ? (long?)pgBr.WorkDepartment : null;
                        break;
                    case "companyID":
                        setClauses.Add("companyID = @companyID");
                        parameters["companyID"] = pgBr.companyID != null ? (long?)pgBr.companyID : null;
                        break;
                    case "SubContractor":
                        setClauses.Add("SubContractor = @SubContractor");
                        parameters["SubContractor"] = (string?)pgBr.SubContractor?.ToString();
                        break;
                    case "created_at":
                        var createdAt = ConvertToDateTime(pgBr.created_at);
                        setClauses.Add("created_at = @created_at");
                        parameters["created_at"] = createdAt ?? System.DateTime.UtcNow;
                        break;
                    case "updated_at":
                        var updatedAt = ConvertToDateTime(pgBr.updated_at);
                        setClauses.Add("updated_at = @updated_at");
                        parameters["updated_at"] = updatedAt ?? System.DateTime.UtcNow;
                        break;
                    case "facilityID":
                        setClauses.Add("facilityID = @facilityID");
                        parameters["facilityID"] = pgBr.facilityID != null ? (long?)pgBr.facilityID : null;
                        break;
                    case "submitted_by_user_id":
                        setClauses.Add("submitted_by_user_id = @submitted_by_user_id");
                        parameters["submitted_by_user_id"] = pgBr.submitted_by_user_id != null ? (int?)pgBr.submitted_by_user_id : null;
                        break;
                    case "last_modified_by":
                        setClauses.Add("last_modified_by = @last_modified_by");
                        parameters["last_modified_by"] = (string?)pgBr.last_modified_by?.ToString();
                        break;
                    // Note: requestStatus is NOT included - it syncs SQL → PostgreSQL, not the other direction
                    // Note: synced_to_secure, synced_to_secure_at, sync_version are removed from mapping
                    default:
                        // Skip fields we don't know how to handle
                        break;
                }
            }

            if (setClauses.Count == 0)
            {
                // No fields to update
                return;
            }

            // Build and execute UPDATE statement
            var sql = $@"
                UPDATE gk.BadgeRequest
                SET {string.Join(", ", setClauses)}
                WHERE RequestID = @RequestID;";

            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "forward-sync", hypothesisId = "H42", location = "SqlServerRepository.cs:570", message = "UpdateBadgeRequestFieldsFromPostgresAsync - partial update", data = new { pgRequestID = pgBr.RequestID?.ToString() ?? "null", fieldsToSync = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion

            await conn.ExecuteAsync(sql, parameters);
        }

        /// <summary>
        /// Get BadgeRequests from SQL Server with only fields that sync SQL → PostgreSQL
        /// Currently only returns requestStatus field
        /// </summary>
        public async Task<System.Collections.Generic.IEnumerable<dynamic>> GetBadgeRequestFieldsForReverseSyncAsync(System.Collections.Generic.IEnumerable<string> fieldsToSync)
        {
            using var conn = CreateConnection();
            
            var selectFields = new System.Collections.Generic.List<string> { "RequestID" }; // Always include RequestID for matching
            
            foreach (var fieldName in fieldsToSync)
            {
                switch (fieldName)
                {
                    case "requestStatus":
                        selectFields.Add("requestStatus");
                        break;
                    // Add other fields here if needed in the future
                    default:
                        break;
                }
            }

            var sql = $@"
                SELECT {string.Join(", ", selectFields)}
                FROM gk.BadgeRequest
                WHERE RequestID IS NOT NULL";

            // #region agent log
            try {
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H43", location = "SqlServerRepository.cs:600", message = "GetBadgeRequestFieldsForReverseSyncAsync - field-specific query", data = new { fieldsToSync = string.Join(", ", fieldsToSync), selectFields = string.Join(", ", selectFields) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion

            return await conn.QueryAsync<dynamic>(sql);
        }

        /// <summary>
        /// Get BadgeRequest_Contractor records from SQL Server with only fields that sync SQL → PostgreSQL
        /// Currently returns processedDate, badgeProcessor, badgeAction
        /// </summary>
        public async Task<System.Collections.Generic.IEnumerable<dynamic>> GetBadgeRequestContractorFieldsForReverseSyncAsync(System.Collections.Generic.IEnumerable<string> fieldsToSync)
        {
            using var conn = CreateConnection();
            
            var selectFields = new System.Collections.Generic.List<string> { "id", "RequestID" }; // Always include id and RequestID for matching
            
            foreach (var fieldName in fieldsToSync)
            {
                switch (fieldName)
                {
                    case "processedDate":
                        selectFields.Add("processedDate");
                        break;
                    case "badgeProcessor":
                        selectFields.Add("badgeProcessor");
                        break;
                    case "badgeAction":
                        selectFields.Add("badgeAction");
                        break;
                    // Add other fields here if needed in the future
                    default:
                        break;
                }
            }

            var sql = $@"
                SELECT {string.Join(", ", selectFields)}
                FROM gk.BadgeRequest_Contractor
                WHERE id IS NOT NULL";

            // #region agent log
            try {
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H44", location = "SqlServerRepository.cs:640", message = "GetBadgeRequestContractorFieldsForReverseSyncAsync - field-specific query", data = new { fieldsToSync = string.Join(", ", fieldsToSync), selectFields = string.Join(", ", selectFields) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion

            return await conn.QueryAsync<dynamic>(sql);
        }

        public async Task<IEnumerable<dynamic>> GetApproversAsync()
        {
            using var conn = CreateConnection();
            var result = await conn.QueryAsync(@"
                SELECT ApproverID, LastName, FirstName, Approver, Title, Department, Notes, ApproverEmail, Status, CreatedAt, UpdatedAt, FacilityID
                FROM gk.Approver");
            
            // #region agent log
            try {
                var resultList = result.ToList();
                var sample = resultList.Take(3).Select(r => new { 
                    ApproverID = r.ApproverID?.ToString(), 
                    ApproverIDType = r.ApproverID?.GetType().Name,
                    FacilityID = r.FacilityID?.ToString(),
                    LastName = r.LastName?.ToString(),
                    FirstName = r.FirstName?.ToString()
                }).ToList();
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H2", location = "SqlServerRepository.cs:200", message = "GetApproversAsync result", data = new { count = resultList.Count, sample = sample }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n");
            } catch { }
            // #endregion
            
            return result;
        }
    }
}
