using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace GateKeeperAgent
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            // Check if mapping document generation is requested
            if (args.Length > 0 && args[0] == "generate-mapping-doc")
            {
                var outputPath = args.Length > 1 ? args[1] : Path.Combine(Directory.GetCurrentDirectory(), "Field_Mapping_Comparison.docx");
                MappingDocumentGenerator.GenerateMappingComparisonDocument(outputPath);
                Console.WriteLine($"Mapping comparison document generated: {outputPath}");
                return;
            }
            
            // Check if manual sync mode is requested
            if (args.Length > 0 && args[0] == "manual-sync")
            {
                await ManualSync.RunManualSync(args);
                return;
            }
            
            try
            {
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] GateKeeperAgent starting...");
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Current directory: {Directory.GetCurrentDirectory()}");
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] AppSettings.json exists: {File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"))}");
                
                var host = Host.CreateDefaultBuilder(args)
                    .UseWindowsService(options =>
                    {
                        options.ServiceName = "GateKeeperSyncService";
                    })
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        // Get the directory where the executable is located (works for Windows services)
                        var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        var exeDirectory = Path.GetDirectoryName(exePath);
                        var basePath = exeDirectory ?? Directory.GetCurrentDirectory();
                        
                        config.SetBasePath(basePath);
                        var configPath = Path.Combine(basePath, "appsettings.json");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Executable path: {exePath}");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Base path: {basePath}");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Loading configuration from: {configPath}");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Config file exists: {File.Exists(configPath)}");
                        
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "post-fix", hypothesisId = "H4", location = "Program.cs:23", message = "Config path resolution", data = new { exePath = exePath, basePath = basePath, configPath = configPath, configExists = File.Exists(configPath) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        
                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                    })
                    .ConfigureServices((context, services) =>
                    {
                        var configuration = context.Configuration;
                        
                        var sqlConnStr = configuration["SqlServer:ConnectionString"] ?? string.Empty;
                        var pgConnStr = configuration["Postgres:ConnectionString"] ?? string.Empty;
                        
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H2", location = "Program.cs:34", message = "Postgres connection string loaded", data = new { length = pgConnStr.Length, preview = pgConnStr.Length > 50 ? pgConnStr.Substring(0, 50) + "..." : pgConnStr, startsWithPostgresql = pgConnStr.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] SQL Connection String length: {sqlConnStr.Length}");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] PostgreSQL Connection String length: {pgConnStr.Length}");
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] PostgreSQL Connection String preview: {(pgConnStr.Length > 50 ? pgConnStr.Substring(0, 50) + "..." : pgConnStr)}");

                        services.AddSingleton(new SqlConfig
                        {
                            ConnectionString = sqlConnStr
                        });

                        services.AddSingleton(new PostgresConfig
                        {
                            ConnectionString = pgConnStr
                        });

                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Registering services...");
                        services.AddSingleton<SqlServerRepository>();
                        services.AddSingleton<PostgresRepository>();

                        services.AddHostedService<SyncService>();
                        Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Services registered successfully");
                    })
                    .Build();

                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Host built successfully, starting...");
                await host.RunAsync();
            }
            catch (Exception ex)
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H4", location = "Program.cs:62", message = "FATAL ERROR in Main", data = new { message = ex.Message, innerException = ex.InnerException?.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(300, ex.StackTrace?.Length ?? 0)) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] FATAL ERROR: {ex.Message}");
                Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Inner exception: {ex.InnerException.Message}");
                    Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Inner stack trace: {ex.InnerException.StackTrace}");
                }
                Environment.Exit(1);
            }
        }
    }

    // 👇 These two classes are what your error is complaining about.
    //    They MUST be inside the GateKeeperAgent namespace so that
    //    SqlServerRepository and PostgresRepository can see them.

    public class SqlConfig
    {
        public string ConnectionString { get; set; } = string.Empty;
    }

    public class PostgresConfig
    {
        public string ConnectionString { get; set; } = string.Empty;
    }
}
