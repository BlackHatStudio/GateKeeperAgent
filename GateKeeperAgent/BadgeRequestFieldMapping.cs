using System.Collections.Generic;

namespace GateKeeperAgent
{
    /// <summary>
    /// Field-level sync direction mapping for BadgeRequest table
    /// Based on FIELD_MAPPING_EXCEL V2.csv lines 124-143
    /// </summary>
    public enum SyncDirection
    {
        PostgresToSqlServer,
        SqlServerToPostgres,
        RemoveMapping  // Don't sync this field
    }

    /// <summary>
    /// Field mapping configuration for BadgeRequest table
    /// Defines which fields sync in which direction
    /// </summary>
    public static class BadgeRequestFieldMapping
    {
        /// <summary>
        /// Maps field names to their sync direction
        /// Key: Field name (PostgreSQL/SQL Server field name - they match)
        /// Value: Sync direction
        /// </summary>
        public static Dictionary<string, SyncDirection> FieldDirections = new()
        {
            { "RequestID", SyncDirection.PostgresToSqlServer },
            { "MotivaApproverID", SyncDirection.PostgresToSqlServer },
            { "requestStatus", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE: Only syncs SQL → PostgreSQL
            { "RequestType", SyncDirection.PostgresToSqlServer },
            { "JobStart", SyncDirection.PostgresToSqlServer },
            { "JobEnd", SyncDirection.PostgresToSqlServer },
            { "JobDescription", SyncDirection.PostgresToSqlServer },
            { "AfterHours", SyncDirection.PostgresToSqlServer },
            { "ISNetStatus", SyncDirection.PostgresToSqlServer },
            { "WorkDepartment", SyncDirection.PostgresToSqlServer },
            { "companyID", SyncDirection.PostgresToSqlServer },
            { "SubContractor", SyncDirection.PostgresToSqlServer },
            { "created_at", SyncDirection.PostgresToSqlServer },
            { "updated_at", SyncDirection.PostgresToSqlServer },
            { "facilityID", SyncDirection.PostgresToSqlServer },
            { "submitted_by_user_id", SyncDirection.PostgresToSqlServer },
            { "synced_to_secure", SyncDirection.RemoveMapping },  // Don't sync
            { "synced_to_secure_at", SyncDirection.RemoveMapping },  // Don't sync
            { "last_modified_by", SyncDirection.PostgresToSqlServer },
            { "sync_version", SyncDirection.RemoveMapping }  // Don't sync
        };

        /// <summary>
        /// Get all fields that sync from PostgreSQL to SQL Server
        /// </summary>
        public static IEnumerable<string> GetPostgresToSqlServerFields()
        {
            foreach (var kvp in FieldDirections)
            {
                if (kvp.Value == SyncDirection.PostgresToSqlServer)
                {
                    yield return kvp.Key;
                }
            }
        }

        /// <summary>
        /// Get all fields that sync from SQL Server to PostgreSQL
        /// </summary>
        public static IEnumerable<string> GetSqlServerToPostgresFields()
        {
            foreach (var kvp in FieldDirections)
            {
                if (kvp.Value == SyncDirection.SqlServerToPostgres)
                {
                    yield return kvp.Key;
                }
            }
        }

        /// <summary>
        /// Check if a field should be synced from PostgreSQL to SQL Server
        /// </summary>
        public static bool ShouldSyncPostgresToSqlServer(string fieldName)
        {
            return FieldDirections.TryGetValue(fieldName, out var direction) && 
                   direction == SyncDirection.PostgresToSqlServer;
        }

        /// <summary>
        /// Check if a field should be synced from SQL Server to PostgreSQL
        /// </summary>
        public static bool ShouldSyncSqlServerToPostgres(string fieldName)
        {
            return FieldDirections.TryGetValue(fieldName, out var direction) && 
                   direction == SyncDirection.SqlServerToPostgres;
        }
    }

    /// <summary>
    /// Field mapping configuration for BadgeRequest_Contractor table
    /// Based on FIELD_MAPPING_EXCEL V2.csv lines 152-167
    /// </summary>
    public static class BadgeRequestContractorFieldMapping
    {
        /// <summary>
        /// Maps field names to their sync direction
        /// Key: Field name (PostgreSQL/SQL Server field name - they match)
        /// Value: Sync direction
        /// </summary>
        public static Dictionary<string, SyncDirection> FieldDirections = new()
        {
            { "id", SyncDirection.PostgresToSqlServer },
            { "RequestID", SyncDirection.PostgresToSqlServer },
            { "ContractorID", SyncDirection.PostgresToSqlServer },
            { "lastName", SyncDirection.PostgresToSqlServer },
            { "firstName", SyncDirection.PostgresToSqlServer },
            { "contractorname", SyncDirection.PostgresToSqlServer },
            { "AccessTypeID", SyncDirection.PostgresToSqlServer },
            { "vehicle_type", SyncDirection.PostgresToSqlServer },
            { "vehicle_color", SyncDirection.PostgresToSqlServer },
            { "vehicle_license_plate", SyncDirection.PostgresToSqlServer },
            { "GateID", SyncDirection.PostgresToSqlServer },
            { "created_at", SyncDirection.PostgresToSqlServer },
            { "updated_at", SyncDirection.PostgresToSqlServer },
            { "processedDate", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE: Only syncs SQL → PostgreSQL
            { "badgeProcessor", SyncDirection.SqlServerToPostgres },  // SPECIAL CASE: Only syncs SQL → PostgreSQL
            { "badgeAction", SyncDirection.SqlServerToPostgres }     // SPECIAL CASE: Only syncs SQL → PostgreSQL
        };

        /// <summary>
        /// Get all fields that sync from PostgreSQL to SQL Server
        /// </summary>
        public static IEnumerable<string> GetPostgresToSqlServerFields()
        {
            foreach (var kvp in FieldDirections)
            {
                if (kvp.Value == SyncDirection.PostgresToSqlServer)
                {
                    yield return kvp.Key;
                }
            }
        }

        /// <summary>
        /// Get all fields that sync from SQL Server to PostgreSQL
        /// </summary>
        public static IEnumerable<string> GetSqlServerToPostgresFields()
        {
            foreach (var kvp in FieldDirections)
            {
                if (kvp.Value == SyncDirection.SqlServerToPostgres)
                {
                    yield return kvp.Key;
                }
            }
        }

        /// <summary>
        /// Check if a field should be synced from PostgreSQL to SQL Server
        /// </summary>
        public static bool ShouldSyncPostgresToSqlServer(string fieldName)
        {
            return FieldDirections.TryGetValue(fieldName, out var direction) && 
                   direction == SyncDirection.PostgresToSqlServer;
        }

        /// <summary>
        /// Check if a field should be synced from SQL Server to PostgreSQL
        /// </summary>
        public static bool ShouldSyncSqlServerToPostgres(string fieldName)
        {
            return FieldDirections.TryGetValue(fieldName, out var direction) && 
                   direction == SyncDirection.SqlServerToPostgres;
        }
    }
}
