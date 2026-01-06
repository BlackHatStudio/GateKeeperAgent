using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Npgsql;
using Microsoft.Extensions.Logging;

namespace GateKeeperAgent
{
    public class PostgresRepository
    {
        private readonly PostgresConfig _config;

        public PostgresRepository(PostgresConfig config)
        {
            _config = config;
        }

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                using var conn = await CreateAndOpenConnectionAsync();
                var result = await conn.ExecuteScalarAsync<string>("SELECT version()");
                return !string.IsNullOrEmpty(result);
            }
            catch (Exception ex)
            {
                // Log the actual error for debugging
                Console.WriteLine($"PostgreSQL connection test failed: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return false;
            }
        }

        public string GetConnectionInfo()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_config.ConnectionString))
                {
                    return "Connection string is empty";
                }
                
                if (_config.ConnectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
                {
                    var uri = new Uri(_config.ConnectionString);
                    return $"Host={uri.Host}, Port={uri.Port}, Database={uri.AbsolutePath.TrimStart('/')}, Username={uri.UserInfo.Split(':')[0]}";
                }
                else
                {
                    // Parse manually to avoid Npgsql parsing issues
                    var parts = _config.ConnectionString.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    var host = "";
                    var port = "";
                    var database = "";
                    var username = "";
                    
                    foreach (var part in parts)
                    {
                        if (string.IsNullOrWhiteSpace(part))
                            continue;
                            
                        var keyValue = part.Split(new[] { '=' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        if (keyValue.Length == 2)
                        {
                            var key = keyValue[0].Trim().ToLowerInvariant();
                            var value = keyValue[1].Trim();
                            
                            switch (key)
                            {
                                case "host":
                                    host = value;
                                    break;
                                case "port":
                                    port = value;
                                    break;
                                case "database":
                                    database = value;
                                    break;
                                case "username":
                                case "user id":
                                case "user":
                                    username = value;
                                    break;
                            }
                        }
                    }
                    
                    return $"Host={host}, Port={port}, Database={database}, Username={username}";
                }
            }
            catch (Exception ex)
            {
                return $"Unable to parse connection string: {ex.Message}";
            }
        }

        private async Task<IDbConnection> CreateAndOpenConnectionAsync()
        {
            try
            {
                // #region agent log
                try { 
                    var connStrPreview = _config.ConnectionString?.Length > 100 ? _config.ConnectionString.Substring(0, 100) + "..." : _config.ConnectionString;
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H20", location = "PostgresRepository.cs:109", message = "CreateAndOpenConnectionAsync entry", data = new { connectionStringLength = _config.ConnectionString?.Length ?? 0, connectionStringStartsWithPostgresql = _config.ConnectionString?.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ?? false, connectionStringPreview = connStrPreview, threadId = System.Threading.Thread.CurrentThread.ManagedThreadId }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                
                if (string.IsNullOrWhiteSpace(_config.ConnectionString))
                {
                    throw new Exception("PostgreSQL connection string is empty or null");
                }
                
                NpgsqlConnection conn;
                string password = ""; // Declare outside if/else for logging
                string parsedPassword = ""; // Declare outside if/else for logging
                
                // Check if connection string is URI format - parse it manually
                if (_config.ConnectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"Parsing URI format connection string manually");
                    // Parse URI format: postgresql://username:password@host:port/database
                    var uri = new Uri(_config.ConnectionString);
                    var userInfo = uri.UserInfo.Split(':');
                    var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "";
                    password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
                    var host = uri.Host;
                    var port = uri.Port == -1 ? 5432 : uri.Port;
                    var database = uri.AbsolutePath.TrimStart('/');
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H21", location = "PostgresRepository.cs:127", message = "URI parsed - credentials extracted", data = new { username = username, usernameLength = username?.Length ?? 0, passwordLength = password?.Length ?? 0, passwordFirstChar = password?.Length > 0 ? password[0].ToString() : "empty", passwordLastChar = password?.Length > 0 ? password[password.Length - 1].ToString() : "empty", host = host, port = port, database = database, userInfoRaw = uri.UserInfo, userInfoParts = userInfo.Length }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Extract sslmode and pgbouncer from query string if present
                    var sslMode = SslMode.Require;
                    bool pgbouncer = false;
                    if (!string.IsNullOrEmpty(uri.Query))
                    {
                        var query = uri.Query.TrimStart('?');
                        var queryParts = query.Split('&');
                        foreach (var part in queryParts)
                        {
                            var keyValue = part.Split('=');
                            if (keyValue.Length == 2)
                            {
                                if (keyValue[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (Enum.TryParse<SslMode>(keyValue[1], true, out var parsedSslMode))
                                        sslMode = parsedSslMode;
                                }
                                else if (keyValue[0].Equals("pgbouncer", StringComparison.OrdinalIgnoreCase))
                                {
                                    pgbouncer = bool.TryParse(keyValue[1], out var pb) && pb;
                                }
                            }
                        }
                    }
                    
                    if (pgbouncer)
                    {
                        Console.WriteLine("pgbouncer=true detected - using pooler mode");
                    }
                    
                    Console.WriteLine($"URI parsed - Host: {host}, Port: {port}, Database: {database}, Username: {username}, SSL Mode: {sslMode}");
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H22", location = "PostgresRepository.cs:167", message = "Before creating NpgsqlConnectionStringBuilder", data = new { username = username, passwordLength = password?.Length ?? 0, host = host, port = port, database = database, sslMode = sslMode.ToString() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Create builder with parsed values
                    var builder = new NpgsqlConnectionStringBuilder
                    {
                        Host = host,
                        Port = port,
                        Database = database,
                        Username = username,
                        Password = password,
                        SslMode = sslMode
                    };
                    
                    Console.WriteLine($"Builder created - Username: '{builder.Username}', Host: '{builder.Host}', Database: '{builder.Database}'");
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H23", location = "PostgresRepository.cs:180", message = "NpgsqlConnectionStringBuilder created", data = new { builderUsername = builder.Username, builderPasswordLength = builder.Password?.Length ?? 0, builderHost = builder.Host, builderPort = builder.Port, builderDatabase = builder.Database, builderSslMode = builder.SslMode.ToString() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Manually construct connection string to ensure username is preserved exactly
                    // Use 'User Id=' instead of 'Username=' as some versions of Npgsql prefer this
                    var manualConnString = $"Host={host};Port={port};Database={database};User Id={username};Password={password};SSL Mode={sslMode}";
                    Console.WriteLine($"Manual connection string (password hidden): {manualConnString.Replace(password, "***")}");
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H2", location = "PostgresRepository.cs:203", message = "Manual connection string constructed", data = new { host = host, port = port, database = database, username = username, passwordLength = password?.Length ?? 0, sslMode = sslMode.ToString(), connectionStringLength = manualConnString.Length }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Verify manual connection string parses correctly
                    var verifyBuilder = new NpgsqlConnectionStringBuilder(manualConnString);
                    Console.WriteLine($"Verification - Parsed Username: '{verifyBuilder.Username}'");
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H3", location = "PostgresRepository.cs:210", message = "Connection string verification", data = new { expectedUsername = username, parsedUsername = verifyBuilder.Username, usernameMatch = verifyBuilder.Username == username, parsedHost = verifyBuilder.Host, parsedDatabase = verifyBuilder.Database, parsedPort = verifyBuilder.Port }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    if (verifyBuilder.Username != username)
                    {
                        Console.WriteLine($"ERROR: Username mismatch! Expected '{username}' but got '{verifyBuilder.Username}'");
                        throw new Exception($"Username verification failed: Expected '{username}' but got '{verifyBuilder.Username}'");
                    }
                    
                    // Use manually constructed connection string
                    conn = new NpgsqlConnection(manualConnString);
                    Console.WriteLine($"Created NpgsqlConnection with manual connection string containing 'User Id='");
                    
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H1", location = "PostgresRepository.cs:197", message = "NpgsqlConnection created", data = new { connectionStringContainsUser = manualConnString.Contains("User Id="), connectionStringContainsUsername = manualConnString.Contains(username) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                }
                else
                {
                    // Parse key-value format connection string
                    string parsedUsername = "";
                    parsedPassword = "";
                    string parsedHost = "";
                    int parsedPort = 5432;
                    string parsedDatabase = "";
                    SslMode parsedSslMode = SslMode.Require;
                    
                    // Parse the connection string manually to extract parameters
                    var parts = _config.ConnectionString.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var part in parts)
                    {
                        if (string.IsNullOrWhiteSpace(part))
                            continue;
                            
                        var keyValue = part.Split(new[] { '=' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        if (keyValue.Length == 2)
                        {
                            var key = keyValue[0].Trim();
                            var value = keyValue[1].Trim();
                            
                            if (string.IsNullOrEmpty(value))
                                continue;
                            
                            switch (key.ToLowerInvariant())
                            {
                                case "host":
                                    parsedHost = value;
                                    break;
                                case "port":
                                    if (int.TryParse(value, out var port))
                                        parsedPort = port;
                                    break;
                                case "database":
                                    parsedDatabase = value;
                                    break;
                                case "username":
                                case "user id":
                                case "user":
                                case "userid":
                                    parsedUsername = value;
                                    break;
                                case "password":
                                    parsedPassword = value;
                                    break;
                                case "sslmode":
                                    if (Enum.TryParse<SslMode>(value, true, out var sslMode))
                                        parsedSslMode = sslMode;
                                    break;
                            }
                        }
                    }
                    
                    // Validate that required fields are set
                    if (string.IsNullOrEmpty(parsedHost))
                        throw new Exception("PostgreSQL connection string missing Host parameter");
                    if (string.IsNullOrEmpty(parsedUsername))
                        throw new Exception("PostgreSQL connection string missing Username parameter");
                    
                    // Create builder with properties set directly - this should work correctly
                    var builder = new NpgsqlConnectionStringBuilder
                    {
                        Host = parsedHost,
                        Port = parsedPort,
                        Database = parsedDatabase,
                        Username = parsedUsername,
                        Password = parsedPassword,
                        SslMode = parsedSslMode
                    };
                    
                    Console.WriteLine($"Builder properties - Host: {builder.Host}, Username: {builder.Username}, Database: {builder.Database}");
                    Console.WriteLine($"Builder.ConnectionString (password hidden): {builder.ConnectionString.Replace(parsedPassword, "***")}");
                    
                    // Use builder's ConnectionString property
                    conn = new NpgsqlConnection(builder.ConnectionString);
                    Console.WriteLine($"Using builder.ConnectionString (password hidden): {builder.ConnectionString.Replace(parsedPassword, "***")}");
                }
                
                Console.WriteLine($"Attempting to open PostgreSQL connection...");
                
                // Retry logic for circuit breaker errors
                int maxRetries = 3;
                int retryDelaySeconds = 5;
                Npgsql.PostgresException? lastException = null;
                
                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    try
                    {
                        // #region agent log
                        try { 
                            var connStrForLog = conn.ConnectionString?.Length > 200 ? conn.ConnectionString.Substring(0, 200) + "..." : conn.ConnectionString;
                            // Hide password in connection string for logging
                            var connStrHidden = connStrForLog;
                            if (!string.IsNullOrEmpty(password))
                                connStrHidden = connStrHidden?.Replace(password, "***");
                            if (!string.IsNullOrEmpty(parsedPassword))
                                connStrHidden = connStrHidden?.Replace(parsedPassword, "***");
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H24", location = "PostgresRepository.cs:318", message = "Before OpenAsync - connection attempt", data = new { attempt = attempt, maxRetries = maxRetries, connectionStringPreview = connStrHidden, threadId = System.Threading.Thread.CurrentThread.ManagedThreadId }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                        
                        await conn.OpenAsync();
                        
                        // #region agent log
                        try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H3", location = "PostgresRepository.cs:331", message = "After OpenAsync success", data = new { attempt = attempt }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                        // #endregion
                        
                        Console.WriteLine("PostgreSQL connection opened successfully!");
                        return conn; // Success - return connection
                    }
                    catch (Npgsql.PostgresException ex) when (ex.SqlState == "XX000" && ex.MessageText?.Contains("Circuit breaker") == true)
                    {
                        lastException = ex;
                        if (attempt < maxRetries)
                        {
                            // #region agent log
                            try { 
                                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H6", location = "PostgresRepository.cs:340", message = "Circuit breaker detected - retrying", data = new { attempt = attempt, maxRetries = maxRetries, retryDelaySeconds = retryDelaySeconds }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                            } catch { }
                            // #endregion
                            
                            Console.WriteLine($"Circuit breaker open - waiting {retryDelaySeconds} seconds before retry {attempt + 1}/{maxRetries}...");
                            await System.Threading.Tasks.Task.Delay(retryDelaySeconds * 1000);
                            
                            // Create a new connection for retry
                            conn.Dispose();
                            if (_config.ConnectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
                            {
                                var uri = new Uri(_config.ConnectionString);
                                var userInfo = uri.UserInfo.Split(':');
                                var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "";
                                password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
                                var host = uri.Host;
                                var port = uri.Port == -1 ? 5432 : uri.Port;
                                var database = uri.AbsolutePath.TrimStart('/');
                                var sslMode = SslMode.Require;
                                var manualConnString = $"Host={host};Port={port};Database={database};User Id={username};Password={password};SSL Mode={sslMode}";
                                conn = new NpgsqlConnection(manualConnString);
                            }
                            else
                            {
                                conn = new NpgsqlConnection(_config.ConnectionString);
                            }
                            
                            retryDelaySeconds *= 2; // Exponential backoff
                        }
                        else
                        {
                            // #region agent log
                            try { 
                                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H7", location = "PostgresRepository.cs:365", message = "Circuit breaker - max retries exceeded", data = new { maxRetries = maxRetries }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                            } catch { }
                            // #endregion
                            
                            break; // Exit loop to throw exception below
                        }
                    }
                }
                
                // If we get here, all retries failed
                if (lastException != null)
                {
                    throw lastException;
                }
                throw new Exception("Failed to open PostgreSQL connection after retries");
                
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H3", location = "PostgresRepository.cs:290", message = "After OpenAsync success", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                
                Console.WriteLine("PostgreSQL connection opened successfully!");
                return conn;
            }
            catch (Npgsql.PostgresException ex)
            {
                // #region agent log
                try { 
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H4", location = "PostgresRepository.cs:333", message = "PostgresException caught - authentication failure", data = new { messageText = ex.MessageText, sqlState = ex.SqlState, severity = ex.Severity, detail = ex.Detail, hint = ex.Hint, isCircuitBreaker = ex.MessageText?.Contains("Circuit breaker") ?? false }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                Console.WriteLine($"PostgreSQL PostgresException: {ex.MessageText} (SQL State: {ex.SqlState})");
                throw new Exception($"PostgreSQL connection error: {ex.MessageText} (SQL State: {ex.SqlState}, Severity: {ex.Severity}, Detail: {ex.Detail})", ex);
            }
            catch (Npgsql.NpgsqlException ex)
            {
                // #region agent log
                try { 
                    var isAuthError = (ex.Message?.Contains("authentication") ?? false) || (ex.InnerException?.Message?.Contains("authentication") ?? false);
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "connection", hypothesisId = "H5", location = "PostgresRepository.cs:345", message = "NpgsqlException caught - connection failure", data = new { message = ex.Message, innerException = ex.InnerException?.Message, errorCode = ex.ErrorCode.ToString(), isAuthenticationError = isAuthError }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                Console.WriteLine($"Npgsql NpgsqlException: {ex.Message}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                throw new Exception($"Npgsql connection error: {ex.Message} (Inner: {ex.InnerException?.Message})", ex);
            }
            catch (Exception ex)
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H3", location = "PostgresRepository.cs:225", message = "General Exception caught", data = new { message = ex.Message, innerException = ex.InnerException?.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(200, ex.StackTrace?.Length ?? 0)) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                Console.WriteLine($"General Exception: {ex.Message}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                throw new Exception($"Failed to connect to PostgreSQL: {ex.Message}", ex);
            }
        }

        // ---------- Lookup upserts ----------

        public async Task UpsertContractorsAsync(IEnumerable<dynamic> contractors)
        {
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "PostgresRepository.cs:335", message = "UpsertContractorsAsync entry - checking contractor table schema", data = new { contractorCount = contractors.Count() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            // First, check the actual column name in the contractor table
            using var conn = await CreateAndOpenConnectionAsync();
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H2", location = "PostgresRepository.cs:342", message = "Querying contractor table schema for company column", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            var schemaQuery = @"
                SELECT column_name, data_type 
                FROM information_schema.columns 
                WHERE table_schema = 'public' 
                AND table_name = 'contractor' 
                AND (LOWER(column_name) LIKE '%company%' OR column_name LIKE '%Company%')
                ORDER BY column_name;";
            
            var companyColumns = await conn.QueryAsync<(string column_name, string data_type)>(schemaQuery);
            
            // #region agent log
            try { 
                var columnList = companyColumns?.Select(c => new { name = c.column_name ?? "null", type = c.data_type ?? "null" }).ToArray() ?? new object[0];
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H3", location = "PostgresRepository.cs:356", message = "Contractor table company columns found", data = new { columnCount = companyColumns?.Count() ?? 0, columns = columnList }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch (Exception ex) {
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H3", location = "PostgresRepository.cs:356", message = "Error logging columns", data = new { error = ex.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            }
            // #endregion
            
            var firstColumn = companyColumns?.FirstOrDefault();
            var companyColumnName = firstColumn?.column_name;
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H3A", location = "PostgresRepository.cs:370", message = "First column result", data = new { firstColumnIsNull = firstColumn == null, columnName = companyColumnName ?? "null", columnNameIsEmpty = string.IsNullOrEmpty(companyColumnName) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            if (string.IsNullOrEmpty(companyColumnName))
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H4", location = "PostgresRepository.cs:374", message = "No company column found in contractor table - using CSV default", data = new { columnCount = companyColumns?.Count() ?? 0 }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                // Fallback to CSV specification: companyID -> companyid (lowercase)
                companyColumnName = "companyid";
                Console.WriteLine($"Warning: Could not detect company column name, using CSV default: {companyColumnName}");
            }
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H5", location = "PostgresRepository.cs:385", message = "Using detected company column name", data = new { companyColumnName = companyColumnName ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            // Build SQL with the detected column name
            // Per CSV: companyID (SQL Server) -> companyid (PostgreSQL, lowercase)
            // Quote only if the actual column name contains uppercase letters or special characters
            if (string.IsNullOrEmpty(companyColumnName))
            {
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H4B", location = "PostgresRepository.cs:391", message = "companyColumnName is null or empty before quoting", data = new { companyColumnName = companyColumnName ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
                throw new InvalidOperationException("companyColumnName cannot be null or empty when building SQL");
            }
            
            var quotedColumnName = companyColumnName != companyColumnName.ToLower() 
                ? $"\"{companyColumnName}\"" 
                : companyColumnName;
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H4C", location = "PostgresRepository.cs:400", message = "Column name quoting decision", data = new { companyColumnName = companyColumnName, quotedColumnName = quotedColumnName, needsQuoting = companyColumnName != companyColumnName.ToLower() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            var sql = $@"
                INSERT INTO contractor
                (contractorid, lastname, firstname, badgenum, badgestatus,
                 badgetype, {quotedColumnName}, backgrounddate, istc_basicdate, istc_pamc09date)
                VALUES
                (@ContractorID, @LastName, @FirstName, @BadgeNum, @BadgeStatus,
                 @BadgeType, @companyID, @BackgroundDate, @ISTC_BasicDate, @ISTC_PAMC09Date)
                ON CONFLICT (contractorid) DO UPDATE SET
                    lastname = EXCLUDED.lastname,
                    firstname = EXCLUDED.firstname,
                    badgenum = EXCLUDED.badgenum,
                    badgestatus = EXCLUDED.badgestatus,
                    badgetype = EXCLUDED.badgetype,
                    {quotedColumnName} = EXCLUDED.{quotedColumnName},
                    backgrounddate = EXCLUDED.backgrounddate,
                    istc_basicdate = EXCLUDED.istc_basicdate,
                    istc_pamc09date = EXCLUDED.istc_pamc09date,
                    updatedat = now();";
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H6", location = "PostgresRepository.cs:401", message = "Generated SQL for contractor upsert", data = new { sqlPreview = sql.Substring(0, Math.Min(200, sql.Length)), companyColumnName = companyColumnName, quotedColumnName = quotedColumnName }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            var contractorsList = contractors.ToList();
            var total = contractorsList.Count;
            Console.WriteLine($"Starting upsert of {total} contractors...");
            
            // Get valid BadgeStatus IDs from badge_status table to validate FK constraint
            var validBadgeStatusIds = new HashSet<long>();
            try
            {
                var badgeStatusIds = await conn.QueryAsync<long>("SELECT badge_status_id FROM public.badge_status");
                validBadgeStatusIds = new HashSet<long>(badgeStatusIds);
                Console.WriteLine($"Found {validBadgeStatusIds.Count} valid BadgeStatus IDs: {string.Join(", ", validBadgeStatusIds)}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: Could not fetch badge_status IDs: {ex.Message}");
                // If we can't fetch, allow all values (fallback)
            }
            
            // Convert BadgeStatus to long? and validate against badge_status table FK constraint
            // Also convert companyID = 0 to NULL (0 is not a valid foreign key value)
            var contractorsWithConvertedBadgeStatus = contractorsList.Select(c => {
                var dict = (IDictionary<string, object>)c;
                
                // #region agent log
                try { 
                    var contractorID = dict.ContainsKey("ContractorID") ? dict["ContractorID"]?.ToString() : "null";
                    var companyIDBefore = dict.ContainsKey("companyID") ? dict["companyID"]?.ToString() : "null";
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H11", location = "PostgresRepository.cs:425", message = "Before companyID conversion", data = new { contractorID = contractorID, companyID = companyIDBefore }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                
                // Convert companyID = 0 to NULL (0 is not a valid foreign key value)
                if (dict.ContainsKey("companyID") && dict["companyID"] != null)
                {
                    var companyID = dict["companyID"];
                    long? companyIDLong = null;
                    
                    if (companyID is long l)
                    {
                        companyIDLong = l;
                    }
                    else if (companyID is int i)
                    {
                        companyIDLong = i;
                    }
                    else if (companyID is string s && long.TryParse(s, out var parsed))
                    {
                        companyIDLong = parsed;
                    }
                    else if (long.TryParse(companyID.ToString(), out var converted))
                    {
                        companyIDLong = converted;
                    }
                    
                    // Convert 0 to NULL
                    if (companyIDLong.HasValue && companyIDLong.Value == 0)
                    {
                        // #region agent log
                        try { 
                            var contractorID = dict.ContainsKey("ContractorID") ? dict["ContractorID"]?.ToString() : "null";
                            System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H12", location = "PostgresRepository.cs:450", message = "Converting companyID 0 to NULL", data = new { contractorID = contractorID }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                        } catch { }
                        // #endregion
                        dict["companyID"] = null;
                    }
                    else if (companyIDLong.HasValue)
                    {
                        dict["companyID"] = companyIDLong.Value;
                    }
                }
                
                if (dict.ContainsKey("BadgeStatus") && dict["BadgeStatus"] != null)
                {
                    var badgeStatus = dict["BadgeStatus"];
                    long? badgeStatusLong = null;
                    
                    // #region agent log
                    try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H9", location = "PostgresRepository.cs:384", message = "BadgeStatus type before conversion", data = new { badgeStatusType = badgeStatus?.GetType().Name, badgeStatusValue = badgeStatus?.ToString(), isString = badgeStatus is string, isLong = badgeStatus is long, isInt = badgeStatus is int }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                    // #endregion
                    
                    // Convert to long
                    if (badgeStatus is string badgeStatusStr)
                    {
                        if (long.TryParse(badgeStatusStr, out var parsed))
                        {
                            badgeStatusLong = parsed;
                        }
                    }
                    else if (badgeStatus is long l)
                    {
                        badgeStatusLong = l;
                    }
                    else if (badgeStatus is int i)
                    {
                        badgeStatusLong = i;
                    }
                    else
                    {
                        // Try to parse as string
                        if (long.TryParse(badgeStatus.ToString(), out var converted))
                        {
                            badgeStatusLong = converted;
                        }
                    }
                    
                    // Validate against badge_status table FK constraint
                    if (badgeStatusLong.HasValue)
                    {
                        if (validBadgeStatusIds.Count > 0 && !validBadgeStatusIds.Contains(badgeStatusLong.Value))
                        {
                            // #region agent log
                            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H9", location = "PostgresRepository.cs:418", message = "BadgeStatus value not in badge_status table - setting to NULL", data = new { badgeStatusValue = badgeStatusLong.Value, validIds = validBadgeStatusIds.ToList() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                            // #endregion
                            Console.WriteLine($"Warning: BadgeStatus {badgeStatusLong.Value} not found in badge_status table - setting to NULL for contractor {dict["ContractorID"]}");
                            dict["BadgeStatus"] = null; // Use null instead of DBNull.Value for Dapper compatibility
                        }
                        else
                        {
                            dict["BadgeStatus"] = badgeStatusLong.Value;
                            // #region agent log
                            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "startup", hypothesisId = "H9", location = "PostgresRepository.cs:427", message = "BadgeStatus validated and set", data = new { badgeStatusValue = badgeStatusLong.Value }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                            // #endregion
                        }
                    }
                    else
                    {
                        dict["BadgeStatus"] = null; // Use null instead of DBNull.Value for Dapper compatibility
                    }
                }
                else
                {
                    // BadgeStatus is null - ensure it's set to null (Dapper will handle NULL values)
                    dict["BadgeStatus"] = null;
                }
                return c;
            }).ToList();
            
            // Process in batches to show progress
            const int batchSize = 500;
            for (int i = 0; i < contractorsWithConvertedBadgeStatus.Count; i += batchSize)
            {
                var batch = contractorsWithConvertedBadgeStatus.Skip(i).Take(batchSize).ToList();
                
                // #region agent log
                try { 
                    var firstContractor = batch.FirstOrDefault();
                    if (firstContractor != null)
                    {
                        var dict = (IDictionary<string, object>)firstContractor;
                        var badgeStatusType = dict.ContainsKey("BadgeStatus") ? dict["BadgeStatus"]?.GetType().Name : "null";
                        var companyID = dict.ContainsKey("companyID") ? dict["companyID"]?.ToString() : "null";
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H7", location = "PostgresRepository.cs:520", message = "Before ExecuteAsync batch", data = new { batchIndex = i, batchSize = batch.Count(), badgeStatusType = badgeStatusType, firstCompanyID = companyID }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    }
                } catch { }
                // #endregion
                
                try
                {
                    await conn.ExecuteAsync(sql, batch);
                    Console.WriteLine($"Processed {Math.Min(i + batchSize, total)} of {total} contractors...");
                }
                catch (Npgsql.PostgresException ex) when (ex.SqlState == "23503" && ex.Message.Contains("contractor_companyid_fkey"))
                {
                    // #region agent log
                    try { 
                        // Log all companyIDs in this batch to identify the problematic one
                        var companyIDs = batch.Select(c => {
                            var dict = (IDictionary<string, object>)c;
                            return new { 
                                contractorID = dict.ContainsKey("ContractorID") ? dict["ContractorID"]?.ToString() : "null",
                                companyID = dict.ContainsKey("companyID") ? dict["companyID"]?.ToString() : "null"
                            };
                        }).ToArray();
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H8", location = "PostgresRepository.cs:535", message = "Foreign key violation - checking companyIDs in batch", data = new { batchIndex = i, batchSize = batch.Count(), companyIDs = companyIDs, errorMessage = ex.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Check which companyIDs exist in the company table
                    var validCompanyIDs = await conn.QueryAsync<long>("SELECT \"companyID\" FROM company");
                    var validCompanyIDSet = new HashSet<long>(validCompanyIDs);
                    
                    // #region agent log
                    try { 
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H9", location = "PostgresRepository.cs:545", message = "Valid companyIDs from company table", data = new { validCompanyIDCount = validCompanyIDSet.Count, sampleCompanyIDs = validCompanyIDSet.Take(10).ToArray() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    // Find contractors with invalid companyIDs
                    var invalidContractors = batch.Where(c => {
                        var dict = (IDictionary<string, object>)c;
                        if (dict.ContainsKey("companyID") && dict["companyID"] != null)
                        {
                            if (long.TryParse(dict["companyID"].ToString(), out var companyID))
                            {
                                return !validCompanyIDSet.Contains(companyID);
                            }
                        }
                        return false;
                    }).ToList();
                    
                    // #region agent log
                    try { 
                        var invalidDetails = invalidContractors.Select(c => {
                            var dict = (IDictionary<string, object>)c;
                            return new { 
                                contractorID = dict.ContainsKey("ContractorID") ? dict["ContractorID"]?.ToString() : "null",
                                companyID = dict.ContainsKey("companyID") ? dict["companyID"]?.ToString() : "null"
                            };
                        }).ToArray();
                        System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H10", location = "PostgresRepository.cs:560", message = "Contractors with invalid companyIDs", data = new { invalidCount = invalidContractors.Count, invalidDetails = invalidDetails }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                    } catch { }
                    // #endregion
                    
                    var firstInvalid = invalidContractors.FirstOrDefault();
                    var firstContractorID = "unknown";
                    var firstCompanyID = "unknown";
                    if (firstInvalid != null)
                    {
                        var dict = (IDictionary<string, object>)firstInvalid;
                        firstContractorID = dict.ContainsKey("ContractorID") ? dict["ContractorID"]?.ToString() ?? "null" : "unknown";
                        firstCompanyID = dict.ContainsKey("companyID") ? dict["companyID"]?.ToString() ?? "null" : "unknown";
                    }
                    
                    throw new InvalidOperationException(
                        $"Foreign key violation: {invalidContractors.Count} contractor(s) reference companyID(s) that don't exist in the company table. " +
                        $"First invalid contractor: ContractorID={firstContractorID}, CompanyID={firstCompanyID}. " +
                        $"Check debug log for details.", ex);
                }
            }
            Console.WriteLine($"Completed upsert of {total} contractors.");
        }

        public async Task UpsertCompaniesAsync(IEnumerable<dynamic> companies)
        {
            // Company table uses 'companyID' (camelCase) - matches actual PostgreSQL schema: public.company.companyID
            // SQL Server: gk.Company.CompanyID
            const string sql = @"
                INSERT INTO company (""companyID"", name)
                VALUES (@CompanyID, @Name)
                ON CONFLICT (""companyID"") DO UPDATE SET
                    name = EXCLUDED.name,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, companies);
        }

        public async Task UpsertAccessTypesAsync(IEnumerable<dynamic> rows)
        {
            const string sql = @"
                INSERT INTO access_type (access_type_id, name)
                VALUES (@AccessTypeID, @Name)
                ON CONFLICT (access_type_id) DO UPDATE SET
                    name = EXCLUDED.name,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, rows);
        }

        public async Task UpsertGatesAsync(IEnumerable<dynamic> rows)
        {
            const string sql = @"
                INSERT INTO gate (gate_id, name)
                VALUES (@GateID, @Name)
                ON CONFLICT (gate_id) DO UPDATE SET
                    name = EXCLUDED.name,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, rows);
        }

        public async Task UpsertFacilitiesAsync(IEnumerable<dynamic> rows)
        {
            // Map SQL Server gk.Facility (FacilityID bigint) into PostgreSQL facility:
            // - facility.id (bigint PK) = FacilityID
            // - facility.name = Name
            // Per CSV: FacilityID -> id, Name -> name (code field removed per updated CSV)
            const string sql = @"
                INSERT INTO facility (id, name)
                VALUES (@Id, @Name)
                ON CONFLICT (id) DO UPDATE SET
                    name = EXCLUDED.name,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            var facilities = rows.Select(r => new
            {
                Id = (long)r.FacilityID,
                Name = (string)r.Name
            });
            await conn.ExecuteAsync(sql, facilities);
        }

        public async Task UpsertWorkDepartmentsAsync(IEnumerable<dynamic> rows)
        {
            const string sql = @"
                INSERT INTO work_department (work_department_id, name)
                VALUES (@WorkDepartmentID, @Name)
                ON CONFLICT (work_department_id) DO UPDATE SET
                    name = EXCLUDED.name,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, rows);
        }

        public async Task UpsertIsNetStatusesAsync(IEnumerable<dynamic> rows)
        {
            const string sql = @"
                INSERT INTO is_net_status (is_net_status_id, color)
                VALUES (@IsNetStatusID, @Color)
                ON CONFLICT (is_net_status_id) DO UPDATE SET
                    color = EXCLUDED.color,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, rows);
        }

        // ---------- portal_user sync ----------

        public async Task UpsertPortalUsersFromSiteUsersAsync(IEnumerable<dynamic> users)
        {
            // Note: portal_user table uses UUID primary key and company_id is UUID (references portal_company)
            // SiteUser.CompanyID is bigint (references company table, not portal_company)
            // We'll use email as the unique identifier and skip company_id mapping for now
            const string sql = @"
                INSERT INTO portal_user
                    (email, first_name, last_name, is_active, role)
                VALUES
                    (@Email, @FirstName, @LastName, @IsActive, 'user')
                ON CONFLICT (email) DO UPDATE SET
                    first_name = EXCLUDED.first_name,
                    last_name = EXCLUDED.last_name,
                    is_active = EXCLUDED.is_active,
                    updated_at = now();";

            using var conn = await CreateAndOpenConnectionAsync();
            // Map SiteUser to portal_user
            var portalUsers = users.Select(u => new
            {
                Email = (string)u.Email,
                FirstName = (string)u.FirstName,
                LastName = (string)u.LastName,
                IsActive = (bool)u.IsActive
            });
            await conn.ExecuteAsync(sql, portalUsers);
        }

        public async Task<IEnumerable<dynamic>> GetPortalUsersWithoutSiteUserAsync()
        {
            using var conn = await CreateAndOpenConnectionAsync();
            // portal_user doesn't have site_user_id, so we'll return empty for now
            // This method might need to be rethought based on the actual schema
            return await conn.QueryAsync(@"
                SELECT portal_user_id, company_id, first_name, last_name, email, phone, is_active
                FROM portal_user
                LIMIT 0");
        }

        public async Task UpdatePortalUserSiteUserIdAsync(long portalUserId, long siteUserId)
        {
            // Note: portal_user table doesn't have site_user_id column
            // This method may not be applicable with current schema
            // Leaving as no-op for now
            await Task.CompletedTask;
        }

        // ---------- JobRequest sync ----------

        public async Task<IEnumerable<dynamic>> GetPendingJobRequestsAsync()
        {
            using var conn = await CreateAndOpenConnectionAsync();
            
            // Query BadgeRequest table (PascalCase) with synced_to_secure flag
            // Join with portal_user to get email (portal_user doesn't have site_user_id column)
            // site_user_id will be looked up from SQL Server SiteUser table by email in SyncService
            var result = await conn.QueryAsync(@"
                SELECT br.""RequestID"",
                       br.""MotivaApproverID"",
                       br.""requestStatus"",
                       br.""RequestType"",
                       br.""JobStart"",
                       br.""JobEnd"",
                       br.""JobDescription"",
                       br.""AfterHours"",
                       br.""ISNetStatus"",
                       br.""WorkDepartment"",
                       br.""companyID"",
                       br.""SubContractor"",
                       br.""created_at"",
                       br.""updated_at"",
                       br.""facilityID"",
                       br.""submitted_by_user_id"",
                       br.""synced_to_secure"",
                       br.""synced_to_secure_at"",
                       br.""internal_request_id"",
                       br.""last_modified_by"",
                       br.""sync_version"",
                       pu.""email"" AS portal_user_email,
                       br.""RequestID"" AS portal_job_request_id
                FROM ""BadgeRequest"" br
                JOIN ""portal_user"" pu ON pu.""portal_user_id"" = br.""submitted_by_user_id""
                WHERE (br.""synced_to_secure"" = false OR br.""synced_to_secure"" IS NULL)
                  AND pu.""email"" IS NOT NULL");
            
            var resultList = result.ToList();
            
            return resultList;
        }
        
        /// <summary>
        /// Get ALL BadgeRequests for bidirectional sync (not just pending)
        /// Used for timestamp-based conflict resolution - newest update wins
        /// </summary>
        public async Task<IEnumerable<dynamic>> GetAllBadgeRequestsForSyncAsync()
        {
            using var conn = await CreateAndOpenConnectionAsync();
            
            // Get ALL BadgeRequests (not filtered by synced_to_secure) for bidirectional sync
            // Join with portal_user to get email for SiteUser lookup
            var result = await conn.QueryAsync(@"
                SELECT br.""RequestID"",
                       br.""MotivaApproverID"",
                       br.""requestStatus"",
                       br.""RequestType"",
                       br.""JobStart"",
                       br.""JobEnd"",
                       br.""JobDescription"",
                       br.""AfterHours"",
                       br.""ISNetStatus"",
                       br.""WorkDepartment"",
                       br.""companyID"",
                       br.""SubContractor"",
                       br.""created_at"",
                       br.""updated_at"",
                       br.""facilityID"",
                       br.""submitted_by_user_id"",
                       br.""synced_to_secure"",
                       br.""synced_to_secure_at"",
                       br.""internal_request_id"",
                       br.""last_modified_by"",
                       br.""sync_version"",
                       pu.""email"" AS portal_user_email,
                       br.""RequestID"" AS portal_job_request_id
                FROM ""BadgeRequest"" br
                JOIN ""portal_user"" pu ON pu.""portal_user_id"" = br.""submitted_by_user_id""
                WHERE pu.""email"" IS NOT NULL");
            
            return result.ToList();
        }

        public async Task<IEnumerable<dynamic>> GetJobRequestContractorsAsync(long portalJobRequestId)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            // Query BadgeRequest_Contractor table using RequestID (which matches BadgeRequest.RequestID)
            return await conn.QueryAsync(@"
                SELECT *
                FROM ""BadgeRequest_Contractor""
                WHERE ""RequestID"" = @Id",
                new { Id = portalJobRequestId });
        }

        public async Task<IEnumerable<dynamic>> GetJobRequestContractorGatesAsync(long portalJobRequestContractorId)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            // BadgeRequest_Contractor has GateID column directly, but also check badge_request_gate table
            // For now, return the GateID from BadgeRequest_Contractor as a gate record
            return await conn.QueryAsync(@"
                SELECT ""GateID"" as gate_id, ""id"" as portal_job_request_contractor_id
                FROM ""BadgeRequest_Contractor""
                WHERE ""id"" = @Id AND ""GateID"" IS NOT NULL",
                new { Id = portalJobRequestContractorId });
        }

        public async Task MarkJobRequestImportedAsync(long portalJobRequestId, long internalJobRequestId)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H13", location = "PostgresRepository.cs:688", message = "MarkJobRequestImportedAsync - before update", data = new { portalJobRequestId = portalJobRequestId, internalJobRequestId = internalJobRequestId }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            // Update BadgeRequest table to mark as synced
            var rowsAffected = await conn.ExecuteAsync(@"
                UPDATE ""BadgeRequest""
                SET ""synced_to_secure"" = true,
                    ""internal_request_id"" = @InternalId,
                    ""synced_to_secure_at"" = now(),
                    ""updated_at"" = now()
                WHERE ""RequestID"" = @PortalId",
                new { InternalId = internalJobRequestId, PortalId = portalJobRequestId });
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H13", location = "PostgresRepository.cs:700", message = "MarkJobRequestImportedAsync - after update", data = new { portalJobRequestId = portalJobRequestId, internalJobRequestId = internalJobRequestId, rowsAffected = rowsAffected }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            if (rowsAffected == 0)
            {
                throw new InvalidOperationException($"Failed to mark job request {portalJobRequestId} as imported - no rows affected");
            }
        }

        public async Task UpdateJobRequestStatusFromSqlAsync(IEnumerable<dynamic> jobRequests)
        {
            const string sql = @"
                UPDATE ""BadgeRequest""
                SET ""requestStatus"" = @Status,
                    ""updated_at"" = now()
                WHERE ""internal_request_id"" = @JobRequestID;";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, jobRequests);
        }

        // ---------- Reverse sync (SQL Server → PostgreSQL) ----------

        /// <summary>
        /// Get BadgeRequest by SQL Server RequestID (PostgreSQL RequestID maps directly to SQL Server RequestID)
        /// </summary>
        public async Task<dynamic> GetBadgeRequestByRequestIdAsync(long requestId)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                SELECT 
                    ""RequestID"",
                    ""MotivaApproverID"",
                    ""requestStatus"",
                    ""RequestType"",
                    ""JobStart"",
                    ""JobEnd"",
                    ""JobDescription"",
                    ""AfterHours"",
                    ""ISNetStatus"",
                    ""WorkDepartment"",
                    ""companyID"",
                    ""SubContractor"",
                    ""created_at"",
                    ""updated_at"",
                    ""facilityID"",
                    ""submitted_by_user_id"",
                    ""synced_to_secure"",
                    ""synced_to_secure_at"",
                    ""internal_request_id"",
                    ""last_modified_by"",
                    ""sync_version""
                FROM ""BadgeRequest""
                WHERE ""RequestID"" = @RequestId",
                new { RequestId = requestId });
        }
        
        /// <summary>
        /// Legacy method - kept for backward compatibility but now uses RequestID lookup
        /// </summary>
        [System.Obsolete("Use GetBadgeRequestByRequestIdAsync instead - PostgreSQL RequestID maps directly to SQL Server RequestID")]
        public async Task<dynamic> GetBadgeRequestByInternalRequestIdAsync(long internalRequestId)
        {
            // Since PostgreSQL RequestID maps directly to SQL Server RequestID, use RequestID lookup
            return await GetBadgeRequestByRequestIdAsync(internalRequestId);
        }

        /// <summary>
        /// Upsert BadgeRequest from SQL Server to PostgreSQL
        /// Maps ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 124-146
        /// Bidirectional sync - updates PostgreSQL BadgeRequest with SQL Server gk.BadgeRequest data
        /// </summary>
        public async Task UpsertBadgeRequestFromSqlAsync(dynamic sqlBr)
        {
            // Map ALL fields from SQL Server gk.BadgeRequest to PostgreSQL BadgeRequest
            // Field names are the same except synced_to_portal → synced_to_secure
            const string sql = @"
                UPDATE ""BadgeRequest""
                SET 
                    ""MotivaApproverID"" = @MotivaApproverID,
                    ""requestStatus"" = @requestStatus,
                    ""RequestType"" = @RequestType,
                    ""JobStart"" = @JobStart::date,
                    ""JobEnd"" = @JobEnd::date,
                    ""JobDescription"" = @JobDescription,
                    ""AfterHours"" = @AfterHours,
                    ""ISNetStatus"" = @ISNetStatus,
                    ""WorkDepartment"" = @WorkDepartment,
                    ""companyID"" = @companyID,
                    ""SubContractor"" = @SubContractor,
                    ""created_at"" = @created_at,
                    ""updated_at"" = @updated_at,
                    ""facilityID"" = @facilityID,
                    ""submitted_by_user_id"" = @submitted_by_user_id,
                    ""synced_to_secure"" = @synced_to_portal,
                    ""synced_to_secure_at"" = @synced_to_portal_at,
                    ""internal_request_id"" = @RequestID,
                    ""last_modified_by"" = @last_modified_by,
                    ""sync_version"" = @sync_version
                WHERE ""RequestID"" = @RequestID;";

            using var conn = await CreateAndOpenConnectionAsync();
            
            // Convert DateTime to DateOnly for PostgreSQL date columns
            System.DateOnly? jobStart = ConvertToDateOnly(sqlBr.JobStart);
            System.DateOnly? jobEnd = ConvertToDateOnly(sqlBr.JobEnd);
            System.DateTime? createdAt = ConvertToDateTime(sqlBr.created_at);
            System.DateTime? updatedAt = ConvertToDateTime(sqlBr.updated_at);
            System.DateTime? syncedToSecureAt = ConvertToDateTime(sqlBr.synced_to_portal_at);
            
            // Convert bit synced_to_portal (SQL) to boolean synced_to_secure (PG)
            bool? syncedToSecure = sqlBr.synced_to_portal != null ? (bool)sqlBr.synced_to_portal : (bool?)null;
            
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H1", location = "PostgresRepository.cs:1155", message = "UpsertBadgeRequestFromSqlAsync - BEFORE processing requestStatus", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", sqlRequestStatusRaw = sqlBr.requestStatus?.ToString() ?? "null", sqlRequestStatusType = sqlBr.requestStatus?.GetType().Name ?? "null" }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            // Normalize requestStatus to lowercase for PostgreSQL CHECK constraint ('pending', 'approved', 'rejected')
            string? requestStatusValue = null;
            if (sqlBr.requestStatus != null)
            {
                var rawValue = sqlBr.requestStatus.ToString();
                if (!string.IsNullOrEmpty(rawValue))
                {
                    requestStatusValue = rawValue.ToLowerInvariant();
                }
            }
            if (string.IsNullOrEmpty(requestStatusValue))
            {
                requestStatusValue = "pending"; // Default value
            }
            
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H2", location = "PostgresRepository.cs:1170", message = "UpsertBadgeRequestFromSqlAsync - AFTER processing requestStatus", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", sqlRequestStatusRaw = sqlBr.requestStatus?.ToString() ?? "null", requestStatusNormalized = requestStatusValue }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            await conn.ExecuteAsync(sql, new
            {
                RequestID = (long)sqlBr.RequestID,
                MotivaApproverID = sqlBr.MotivaApproverID != null ? (long?)sqlBr.MotivaApproverID : null,
                requestStatus = requestStatusValue,
                RequestType = (string?)sqlBr.RequestType?.ToString(),
                JobStart = jobStart,
                JobEnd = jobEnd,
                JobDescription = (string?)sqlBr.JobDescription?.ToString(),
                AfterHours = (string?)sqlBr.AfterHours?.ToString(),
                ISNetStatus = sqlBr.ISNetStatus != null ? (long?)sqlBr.ISNetStatus : null,
                WorkDepartment = sqlBr.WorkDepartment != null ? (long?)sqlBr.WorkDepartment : null,
                companyID = sqlBr.companyID != null ? (long?)sqlBr.companyID : null,
                SubContractor = (string?)sqlBr.SubContractor?.ToString(),
                created_at = createdAt ?? System.DateTime.UtcNow,
                updated_at = updatedAt ?? System.DateTime.UtcNow,
                facilityID = sqlBr.facilityID != null ? (long?)sqlBr.facilityID : null,
                submitted_by_user_id = sqlBr.submitted_by_user_id != null ? (int?)sqlBr.submitted_by_user_id : null,
                synced_to_portal = syncedToSecure,
                synced_to_portal_at = syncedToSecureAt,
                last_modified_by = (string?)sqlBr.last_modified_by?.ToString(),
                sync_version = sqlBr.sync_version != null ? (int?)sqlBr.sync_version : null
            });
            
            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H3", location = "PostgresRepository.cs:1185", message = "UpsertBadgeRequestFromSqlAsync - UPDATE executed", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", requestStatusWritten = requestStatusValue }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            // Verify the value was written correctly
            // #region agent log
            try {
                var verifyResult = await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                    SELECT ""RequestID"", ""requestStatus""
                    FROM ""BadgeRequest""
                    WHERE ""RequestID"" = @RequestID",
                    new { RequestID = (long)sqlBr.RequestID });
                if (verifyResult != null)
                {
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H5", location = "PostgresRepository.cs:1195", message = "UpsertBadgeRequestFromSqlAsync - VERIFIED PostgreSQL value after UPDATE", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", pgRequestStatusAfterUpdate = verifyResult.requestStatus?.ToString() ?? "null", expectedValue = requestStatusValue }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                }
            } catch (System.Exception ex) {
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H5", location = "PostgresRepository.cs:1200", message = "UpsertBadgeRequestFromSqlAsync - VERIFICATION FAILED", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", error = ex.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            }
            // #endregion
        }

        /// <summary>
        /// Update only specific fields in BadgeRequest from SQL Server to PostgreSQL
        /// Used for field-level unidirectional sync
        /// </summary>
        public async Task UpdateBadgeRequestFieldsFromSqlAsync(dynamic sqlBr, System.Collections.Generic.IEnumerable<string> fieldsToSync)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            
            var setClauses = new System.Collections.Generic.List<string>();
            var parameters = new System.Collections.Generic.Dictionary<string, object?>
            {
                { "RequestID", (long)sqlBr.RequestID }
            };

            // Build SET clauses dynamically based on fields to sync
            foreach (var fieldName in fieldsToSync)
            {
                switch (fieldName)
                {
                    case "requestStatus":
                        // Normalize requestStatus to lowercase for PostgreSQL CHECK constraint
                        string? requestStatusValue = null;
                        if (sqlBr.requestStatus != null)
                        {
                            var rawValue = sqlBr.requestStatus.ToString();
                            if (!string.IsNullOrEmpty(rawValue))
                            {
                                requestStatusValue = rawValue.ToLowerInvariant();
                            }
                        }
                        if (string.IsNullOrEmpty(requestStatusValue))
                        {
                            requestStatusValue = "pending"; // Default value
                        }
                        setClauses.Add(@"""requestStatus"" = @requestStatus");
                        parameters["requestStatus"] = requestStatusValue;
                        break;
                    // Add other fields here if needed in the future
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
                UPDATE ""BadgeRequest""
                SET {string.Join(", ", setClauses)}
                WHERE ""RequestID"" = @RequestID;";

            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H40", location = "PostgresRepository.cs:1270", message = "UpdateBadgeRequestFieldsFromSqlAsync - partial update", data = new { sqlRequestID = sqlBr.RequestID?.ToString() ?? "null", fieldsToSync = string.Join(", ", fieldsToSync), setClauses = string.Join(", ", setClauses) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion

            await conn.ExecuteAsync(sql, parameters);
        }

        /// <summary>
        /// Update only specific fields in BadgeRequest_Contractor from SQL Server to PostgreSQL
        /// Used for field-level unidirectional sync (processedDate, badgeProcessor, badgeAction)
        /// </summary>
        public async Task UpdateBadgeRequestContractorFieldsFromSqlAsync(dynamic sqlContractor, System.Collections.Generic.IEnumerable<string> fieldsToSync)
        {
            using var conn = await CreateAndOpenConnectionAsync();
            
            var setClauses = new System.Collections.Generic.List<string>();
            var parameters = new System.Collections.Generic.Dictionary<string, object?>
            {
                { "id", (long)sqlContractor.id }
            };

            // Build SET clauses dynamically based on fields to sync
            foreach (var fieldName in fieldsToSync)
            {
                switch (fieldName)
                {
                    case "processedDate":
                        var processedDate = ConvertToDateTime(sqlContractor.processedDate);
                        setClauses.Add(@"""processedDate"" = @processedDate");
                        parameters["processedDate"] = processedDate;
                        break;
                    case "badgeProcessor":
                        setClauses.Add(@"""badgeProcessor"" = @badgeProcessor");
                        parameters["badgeProcessor"] = (string?)sqlContractor.badgeProcessor?.ToString();
                        break;
                    case "badgeAction":
                        setClauses.Add(@"""badgeAction"" = @badgeAction");
                        parameters["badgeAction"] = (string?)sqlContractor.badgeAction?.ToString();
                        break;
                    // Add other fields here if needed in the future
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
                UPDATE ""BadgeRequest_Contractor""
                SET {string.Join(", ", setClauses)}
                WHERE ""id"" = @id;";

            // #region agent log
            try { 
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "reverse-sync", hypothesisId = "H41", location = "PostgresRepository.cs:1320", message = "UpdateBadgeRequestContractorFieldsFromSqlAsync - partial update", data = new { sqlContractorID = sqlContractor.id?.ToString() ?? "null", fieldsToSync = string.Join(", ", fieldsToSync) }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion

            await conn.ExecuteAsync(sql, parameters);
        }
        
        private System.DateOnly? ConvertToDateOnly(object? value)
        {
            if (value == null) return null;
            if (value is System.DateOnly dateOnly) return dateOnly;
            if (value is System.DateTime dt) return System.DateOnly.FromDateTime(dt);
            if (System.DateTime.TryParse(value.ToString(), out var parsed)) return System.DateOnly.FromDateTime(parsed);
            return null;
        }
        
        private System.DateTime? ConvertToDateTime(object? value)
        {
            if (value == null) return null;
            if (value is System.DateTime dt) return dt;
            if (System.DateTime.TryParse(value.ToString(), out var parsed)) return parsed;
            return null;
        }

        /// <summary>
        /// Upsert BadgeRequest_Contractor from SQL Server to PostgreSQL
        /// Maps ALL fields from CSV: FIELD_MAPPING_EXCEL V2.csv lines 154-170
        /// Bidirectional sync - updates PostgreSQL BadgeRequest_Contractor with SQL Server gk.BadgeRequest_Contractor data
        /// </summary>
        public async Task UpsertBadgeRequestContractorFromSqlAsync(dynamic sqlContractor, long portalRequestId)
        {
            // Map ALL fields from SQL Server gk.BadgeRequest_Contractor to PostgreSQL BadgeRequest_Contractor
            // Field names are identical - direct 1:1 mapping
            const string sql = @"
                UPDATE ""BadgeRequest_Contractor""
                SET 
                    ""RequestID"" = @RequestID,
                    ""ContractorID"" = @ContractorID,
                    ""lastName"" = @lastName,
                    ""firstName"" = @firstName,
                    ""contractorname"" = @contractorname,
                    ""AccessTypeID"" = @AccessTypeID,
                    ""vehicle_type"" = @vehicle_type,
                    ""vehicle_color"" = @vehicle_color,
                    ""vehicle_license_plate"" = @vehicle_license_plate,
                    ""GateID"" = @GateID,
                    ""created_at"" = @created_at,
                    ""updated_at"" = @updated_at,
                    ""processedDate"" = @processedDate,
                    ""badgeProcessor"" = @badgeProcessor,
                    ""badgeAction"" = @badgeAction
                WHERE ""RequestID"" = @RequestID
                  AND ""id"" = @id;";

            using var conn = await CreateAndOpenConnectionAsync();
            
            // Convert timestamps
            System.DateTime? createdAt = ConvertToDateTime(sqlContractor.created_at);
            System.DateTime? updatedAt = ConvertToDateTime(sqlContractor.updated_at);
            System.DateTime? processedDate = ConvertToDateTime(sqlContractor.processedDate);
            
            await conn.ExecuteAsync(sql, new
            {
                id = sqlContractor.id != null ? (long)sqlContractor.id : throw new ArgumentNullException("id"),
                RequestID = portalRequestId,
                ContractorID = sqlContractor.ContractorID != null ? (long?)sqlContractor.ContractorID : null,
                lastName = (string?)sqlContractor.lastName?.ToString(),
                firstName = (string?)sqlContractor.firstName?.ToString(),
                contractorname = (string?)sqlContractor.contractorname?.ToString(),
                AccessTypeID = sqlContractor.AccessTypeID != null ? (long?)sqlContractor.AccessTypeID : null,
                vehicle_type = (string?)sqlContractor.vehicle_type?.ToString(),
                vehicle_color = (string?)sqlContractor.vehicle_color?.ToString(),
                vehicle_license_plate = (string?)sqlContractor.vehicle_license_plate?.ToString(),
                GateID = sqlContractor.GateID != null ? (long?)sqlContractor.GateID : null,
                created_at = createdAt ?? System.DateTime.UtcNow,
                updated_at = updatedAt ?? System.DateTime.UtcNow,
                processedDate = processedDate,
                badgeProcessor = (string?)sqlContractor.badgeProcessor?.ToString(),
                badgeAction = (string?)sqlContractor.badgeAction?.ToString()
            });
        }

        public async Task UpsertBadgeRequestContractorGateFromSqlAsync(dynamic sqlGate, long portalJobRequestContractorId)
        {
            // Map SQL Server JobRequestContractorGate.GateID to PostgreSQL BadgeRequest_Contractor.GateID
            const string sql = @"
                UPDATE ""BadgeRequest_Contractor""
                SET 
                    ""GateID"" = @GateID,
                    ""updated_at"" = now()
                WHERE ""id"" = @PortalJobRequestContractorId;";

            using var conn = await CreateAndOpenConnectionAsync();
            await conn.ExecuteAsync(sql, new
            {
                PortalJobRequestContractorId = portalJobRequestContractorId,
                GateID = sqlGate.GateID != null ? (long?)sqlGate.GateID : null
            });
        }

        // ---------- Approver sync ----------

        public async Task UpsertApproversAsync(IEnumerable<dynamic> approvers)
        {
            // PostgreSQL public.Approver table is a mirror of SQL Server gk.Approver
            // Direct column mapping: ApproverID (bigint PK from SQL Server), LastName, FirstName, Approver, Title, Department, Notes, ApproverEmail, Status, CreatedAt, UpdatedAt, FacilityID
            const string sql = @"
                INSERT INTO public.""Approver""
                (""ApproverID"", ""LastName"", ""FirstName"", ""Approver"", ""Title"", ""Department"", ""Notes"", ""ApproverEmail"", ""Status"", ""CreatedAt"", ""UpdatedAt"", ""FacilityID"")
                VALUES
                (@ApproverID, @LastName, @FirstName, @Approver, @Title, @Department, @Notes, @ApproverEmail, @Status, @CreatedAt, @UpdatedAt, @FacilityID)
                ON CONFLICT (""ApproverID"") DO UPDATE SET
                    ""LastName"" = EXCLUDED.""LastName"",
                    ""FirstName"" = EXCLUDED.""FirstName"",
                    ""Approver"" = EXCLUDED.""Approver"",
                    ""Title"" = EXCLUDED.""Title"",
                    ""Department"" = EXCLUDED.""Department"",
                    ""Notes"" = EXCLUDED.""Notes"",
                    ""ApproverEmail"" = EXCLUDED.""ApproverEmail"",
                    ""Status"" = EXCLUDED.""Status"",
                    ""UpdatedAt"" = EXCLUDED.""UpdatedAt"",
                    ""FacilityID"" = EXCLUDED.""FacilityID"";";

            using var conn = await CreateAndOpenConnectionAsync();
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "PostgresRepository.cs:656", message = "UpsertApproversAsync entry", data = new { approverCount = approvers.Count() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            // Check table structure first
            // #region agent log
            try {
                var tableInfo = await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                    SELECT column_name, data_type, character_maximum_length, is_nullable
                    FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'Approver'
                    ORDER BY ordinal_position");
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "PostgresRepository.cs:664", message = "PostgreSQL Approver table structure", data = new { columns = tableInfo }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n");
            } catch (Exception ex) {
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H1", location = "PostgresRepository.cs:666", message = "Error checking table structure", data = new { error = ex.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n");
            }
            // #endregion
            
            // Map SQL Server Approver to PostgreSQL Approver (direct column mapping)
            // ApproverID is bigint in both databases - keep as long, don't convert to int
            var mappedApprovers = approvers.Select((a, index) => {
                // #region agent log
                try { 
                    var approverId = a.ApproverID;
                    var approverIdType = approverId?.GetType().Name;
                    var facilityId = a.FacilityID;
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H2", location = "PostgresRepository.cs:675", message = "SQL Server Approver data", data = new { index = index, approverId = approverId?.ToString(), approverIdType = approverIdType, facilityId = facilityId?.ToString(), lastName = a.LastName?.ToString(), firstName = a.FirstName?.ToString(), hasCreatedAt = a.CreatedAt != null, hasUpdatedAt = a.UpdatedAt != null }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                
                return new
                {
                    ApproverID = (long)a.ApproverID, // Keep as bigint (long), don't convert to int - PRIMARY KEY from SQL Server
                    LastName = (string?)a.LastName ?? "", // varchar(100) NOT NULL
                    FirstName = (string?)a.FirstName ?? "", // varchar(100) NOT NULL
                    Approver = (string?)a.Approver ?? "", // varchar(202) NOT NULL - ensure not null
                    Title = (string?)a.Title, // varchar(100) NULL
                    Department = (string?)a.Department, // varchar(100) NULL
                    Notes = (string?)a.Notes, // text NULL
                    ApproverEmail = (string?)a.ApproverEmail, // varchar(255) NULL
                    Status = (string?)a.Status, // varchar(50) NULL
                    CreatedAt = a.CreatedAt != null ? (DateTime?)a.CreatedAt : DateTime.UtcNow, // timestamptz NOT NULL
                    UpdatedAt = a.UpdatedAt != null ? (DateTime?)a.UpdatedAt : DateTime.UtcNow, // timestamptz NOT NULL
                    FacilityID = a.FacilityID != null ? (int)a.FacilityID : 0 // integer NOT NULL - ensure not null
                };
            }).ToList();

            var total = mappedApprovers.Count;
            Console.WriteLine($"Starting upsert of {total} approvers...");
            
            // #region agent log
            try { 
                var sampleApprovers = mappedApprovers.Take(3).Select(a => new { a.ApproverID, a.FacilityID, a.LastName, a.FirstName }).ToList();
                System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H3", location = "PostgresRepository.cs:700", message = "Before ExecuteAsync - mapped approvers sample", data = new { total = total, sampleApprovers = sampleApprovers }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
            } catch { }
            // #endregion
            
            try
            {
                await conn.ExecuteAsync(sql, mappedApprovers);
                Console.WriteLine($"Completed upsert of {total} approvers.");
                
                // #region agent log
                try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H3", location = "PostgresRepository.cs:708", message = "UpsertApproversAsync success", data = new { total = total }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
                // #endregion
            }
            catch (Exception ex)
            {
                // #region agent log
                try { 
                    System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H4", location = "PostgresRepository.cs:712", message = "UpsertApproversAsync error", data = new { error = ex.Message, stackTrace = ex.StackTrace?.Substring(0, Math.Min(500, ex.StackTrace?.Length ?? 0)), innerException = ex.InnerException?.Message }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); 
                } catch { }
                // #endregion
                throw;
            }
        }

        // ---------- Delete orphaned records ----------

        public async Task DeleteOrphanedContractorsAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                // If SQL Server has no records, delete all PostgreSQL records
                await conn.ExecuteAsync("DELETE FROM contractor");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM contractor
                    WHERE contractorid NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedCompaniesAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM company");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM company
                    WHERE ""companyID"" NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedAccessTypesAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM access_type");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM access_type
                    WHERE access_type_id NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedGatesAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM gate");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM gate
                    WHERE gate_id NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedFacilitiesAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM facility");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM facility
                    WHERE id NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedWorkDepartmentsAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM work_department");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM work_department
                    WHERE work_department_id NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedIsNetStatusesAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync("DELETE FROM is_net_status");
            }
            else
            {
                await conn.ExecuteAsync(@"
                    DELETE FROM is_net_status
                    WHERE is_net_status_id NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
        }

        public async Task DeleteOrphanedApproversAsync(IEnumerable<long> validIds)
        {
            var validIdsList = validIds.ToList();
            using var conn = await CreateAndOpenConnectionAsync();
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H5", location = "PostgresRepository.cs:840", message = "DeleteOrphanedApproversAsync entry", data = new { validIdsCount = validIdsList.Count, sampleIds = validIdsList.Take(5).ToList() }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
            
            if (!validIdsList.Any())
            {
                await conn.ExecuteAsync(@"DELETE FROM public.""Approver""");
            }
            else
            {
                // public.Approver table uses ApproverID (bigint) as primary key - must match SQL Server type
                await conn.ExecuteAsync(@"
                    DELETE FROM public.""Approver""
                    WHERE ""ApproverID"" NOT IN (SELECT unnest(@ValidIds::bigint[]))",
                    new { ValidIds = validIdsList });
            }
            
            // #region agent log
            try { System.IO.File.AppendAllText(@"c:\DevSolutions\.cursor\debug.log", System.Text.Json.JsonSerializer.Serialize(new { sessionId = "debug-session", runId = "sync", hypothesisId = "H5", location = "PostgresRepository.cs:856", message = "DeleteOrphanedApproversAsync completed", data = new { }, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }) + "\n"); } catch { }
            // #endregion
        }
    }
}
