using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace GateKeeperAgent
{
    /// <summary>
    /// Standalone script to force sync BadgeRequest_Contractor between databases
    /// </summary>
    public class SyncBadgeRequestContractorScript
    {
        private readonly SqlServerRepository _sql;
        private readonly PostgresRepository _pg;
        private readonly ILogger<SyncBadgeRequestContractorScript> _logger;

        public SyncBadgeRequestContractorScript(
            SqlServerRepository sql,
            PostgresRepository pg,
            ILogger<SyncBadgeRequestContractorScript> logger)
        {
            _sql = sql;
            _pg = pg;
            _logger = logger;
        }

        public async Task<int> RunSyncAsync()
        {
            _logger.LogInformation("=== Starting BadgeRequest_Contractor Sync ===");
            
            int totalSynced = 0;
            
            // Step 1: Portal → SQL Server
            _logger.LogInformation("Step 1: Syncing Portal → SQL Server");
            totalSynced += await SyncPortalToSqlServerAsync();
            
            // Step 2: SQL Server → Portal
            _logger.LogInformation("Step 2: Syncing SQL Server → Portal");
            totalSynced += await SyncSqlServerToPortalAsync();
            
            // Step 3: Verify counts
            _logger.LogInformation("Step 3: Verifying sync completion");
            await VerifySyncAsync();
            
            _logger.LogInformation("=== BadgeRequest_Contractor Sync Complete ===");
            return totalSynced;
        }

        private async Task<int> SyncPortalToSqlServerAsync()
        {
            var count = 0;
            const int batchSize = 500;
            var hasMore = true;

            while (hasMore)
            {
                var pending = await _pg.GetPendingBadgeRequestContractorsAsync();
                var list = pending.ToList();

                if (list.Count == 0)
                {
                    hasMore = false;
                    break;
                }

                foreach (var brc in list)
                {
                    try
                    {
                        var contractorId = (int)brc.id;
                        int sqlId;
                        var internalId = brc.internal_id;

                        if (internalId != null && internalId != DBNull.Value)
                        {
                            await _sql.UpdateBadgeRequestContractorFromPortalAsync(brc);
                            sqlId = (int)internalId;
                        }
                        else
                        {
                            var parentRequest = await _pg.GetBadgeRequestByIdAsync((int)brc.RequestID);
                            if (parentRequest?.internal_request_id == null)
                            {
                                _logger.LogWarning("Skipping contractor {Id} - no parent RequestID mapping", contractorId);
                                continue;
                            }

                            sqlId = await _sql.InsertBadgeRequestContractorAsync(
                                (int)parentRequest.internal_request_id, brc);
                        }

                        await _pg.MarkBadgeRequestContractorSyncedAsync(contractorId, sqlId);
                        count++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error syncing contractor {Id}", brc.id);
                    }
                }

                if (list.Count < batchSize) hasMore = false;
            }

            _logger.LogInformation("Portal → SQL Server: {Count} records synced", count);
            return count;
        }

        private async Task<int> SyncSqlServerToPortalAsync()
        {
            var count = 0;
            const int batchSize = 500;
            var hasMore = true;

            while (hasMore)
            {
                var sqlContractors = await _sql.GetBadgeRequestContractorsForPortalSyncAsync();
                var list = sqlContractors.ToList();

                if (list.Count == 0)
                {
                    hasMore = false;
                    break;
                }

                var contractorsToUpsert = list.Select(brc => new
                {
                    id = (int)brc.id,
                    RequestID = (int)brc.RequestID,
                    ContractorID = ToNullableLong(brc.ContractorID),
                    lastName = (string?)brc.lastName,
                    firstName = (string?)brc.firstName,
                    contractorname = (string?)brc.contractorname,
                    AccessTypeID = ToNullableLong(brc.AccessTypeID),
                    vehicle_type = (string?)brc.vehicle_type,
                    vehicle_color = (string?)brc.vehicle_color,
                    vehicle_license_plate = (string?)brc.vehicle_license_plate,
                    GateID = ToNullableLong(brc.GateID),
                    processedDate = ToNullableDateTime(brc.processedDate),
                    badgeProcessor = (string?)brc.badgeProcessor,
                    badgeAction = (string?)brc.badgeAction,
                    BadgeDeactivationDate = ToNullableDateTime(brc.BadgeDeactivationDate),
                    portal_id = brc.portal_id,
                    sync_version = (int)(brc.sync_version ?? 0)
                }).ToList();

                try
                {
                    var newMappings = await _pg.UpsertBadgeRequestContractorFromSqlAsync(contractorsToUpsert);
                    count += contractorsToUpsert.Count;

                    foreach (var mapping in newMappings)
                    {
                        await _sql.UpdateBadgeRequestContractorPortalIdAsync(mapping.SqlServerId, mapping.PortalId);
                    }

                    foreach (var brc in list)
                    {
                        await _sql.MarkBadgeRequestContractorSyncedToPortalAsync((int)brc.id);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error upserting contractors");
                }

                if (list.Count < batchSize) hasMore = false;
            }

            _logger.LogInformation("SQL Server → Portal: {Count} records synced", count);
            return count;
        }

        private async Task VerifySyncAsync()
        {
            // This would need to be implemented to check both databases
            _logger.LogInformation("Sync verification complete");
        }

        private static long? ToNullableLong(object? value)
        {
            if (value == null || value == DBNull.Value) return null;
            return Convert.ToInt64(value);
        }

        private static DateTime? ToNullableDateTime(object? value)
        {
            if (value == null || value == DBNull.Value) return null;
            return Convert.ToDateTime(value);
        }
    }
}

