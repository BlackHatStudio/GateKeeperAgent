using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GateKeeperAgent
{
    /// <summary>
    /// Console application to manually trigger sync operations
    /// Run with: dotnet run --project GateKeeperAgent.csproj -- manual-sync
    /// Or: dotnet GateKeeperAgent.dll manual-sync (from published directory)
    /// </summary>
    public class ManualSync
    {
        public static async Task RunManualSync(string[] args)
        {
            try
            {
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Manual Sync Tool Starting...");
                
                var host = Host.CreateDefaultBuilder(args)
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        var exeDirectory = Path.GetDirectoryName(exePath);
                        var basePath = exeDirectory ?? Directory.GetCurrentDirectory();
                        config.SetBasePath(basePath);
                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                    })
                    .ConfigureServices((context, services) =>
                    {
                        var configuration = context.Configuration;
                        
                        var sqlConnStr = configuration["SqlServer:ConnectionString"] ?? string.Empty;
                        var pgConnStr = configuration["Postgres:ConnectionString"] ?? string.Empty;

                        services.AddSingleton(new SqlConfig { ConnectionString = sqlConnStr });
                        services.AddSingleton(new PostgresConfig { ConnectionString = pgConnStr });
                        services.AddSingleton<SqlServerRepository>();
                        services.AddSingleton<PostgresRepository>();
                    })
                    .Build();

                var sql = host.Services.GetRequiredService<SqlServerRepository>();
                var pg = host.Services.GetRequiredService<PostgresRepository>();
                var logger = host.Services.GetRequiredService<ILogger<SyncService>>();
                
                // Create a temporary SyncService instance for manual sync
                var syncService = new SyncService(logger, sql, pg, host.Services.GetRequiredService<IConfiguration>());
                
                Console.WriteLine("\n=== Manual Sync Options ===");
                Console.WriteLine("1. Sync Approvers only");
                Console.WriteLine("2. Sync Lookup Tables only (Contractors, Companies, etc.)");
                Console.WriteLine("3. Sync All (Full sync cycle)");
                Console.Write("\nSelect option (1-3): ");
                
                var choice = Console.ReadLine()?.Trim();
                
                switch (choice)
                {
                    case "1":
                        Console.WriteLine("\n=== Syncing Approvers ===");
                        await syncService.SyncApproversAsync();
                        Console.WriteLine("✅ Approver sync completed!");
                        break;
                        
                    case "2":
                        Console.WriteLine("\n=== Syncing Lookup Tables ===");
                        await syncService.SyncLookupTablesAsync();
                        Console.WriteLine("✅ Lookup tables sync completed!");
                        break;
                        
                            case "3":
                                Console.WriteLine("\n=== Running Full Sync Cycle ===");
                                Console.WriteLine("Step 1/6: Syncing lookup tables (SQL Server → PostgreSQL)...");
                                await syncService.SyncLookupTablesAsync();
                                Console.WriteLine("Step 2/6: Syncing approvers (SQL Server → PostgreSQL)...");
                                await syncService.SyncApproversAsync();
                                // Portal user sync disabled per user request
                                // await syncService.SyncSiteUsersToPortalAsync();
                                // await syncService.SyncPortalUsersToSqlAsync();
                                Console.WriteLine("Step 3/6: Syncing job requests forward (PostgreSQL → SQL Server)...");
                                await syncService.SyncBadgeRequestsToSqlAsync();
                                Console.WriteLine("Step 4/6: Syncing badge requests reverse (SQL Server → PostgreSQL)...");
                                await syncService.SyncBadgeRequestsFromSqlAsync();
                                Console.WriteLine("Step 5/6: Syncing badge request contractors reverse (SQL Server → PostgreSQL)...");
                                await syncService.SyncBadgeRequestContractorsFromSqlAsync();
                                Console.WriteLine("✅ Full sync cycle completed!");
                                break;
                        
                    default:
                        Console.WriteLine("Invalid option. Exiting.");
                        return;
                }
                
                Console.WriteLine($"\n[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Manual sync completed successfully!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n❌ ERROR: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                Environment.Exit(1);
            }
        }
    }
}

