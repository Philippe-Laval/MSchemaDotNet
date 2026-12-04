using Microsoft.Data.Sqlite;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;
using static Microsoft.ApplicationInsights.MetricDimensionNames.TelemetryContext;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Advanced usage examples for ConnectorFactory.
/// </summary>
[TestClass]
public sealed class ConnectorFactoryAdvancedExamplesTest
{
    private static string? _db1Path;
    private static string? _db2Path;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _db1Path = Path.Combine(Path.GetTempPath(), $"advanced_db1_{Guid.NewGuid():N}.db");
        _db2Path = Path.Combine(Path.GetTempPath(), $"advanced_db2_{Guid.NewGuid():N}.db");

        CreateDatabase(_db1Path, "customers", "id", "name", "email");
        CreateDatabase(_db2Path, "orders", "order_id", "customer_id", "total");
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        try { if (_db1Path != null) File.Delete(_db1Path); } catch { }
        try { if (_db2Path != null) File.Delete(_db2Path); } catch { }
    }

    private static void CreateDatabase(string path, string tableName, params string[] columns)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();

        var columnDefs = string.Join(", ", columns.Select((c, i) => 
            i == 0 ? $"{c} INTEGER PRIMARY KEY" : $"{c} TEXT"));

        command.CommandText = $"CREATE TABLE {tableName} ({columnDefs})";
        command.ExecuteNonQuery();
    }

    [TestMethod]
    public async Task Example1_FactoryWithDependencyInjection()
    {
        Console.WriteLine("\n=== Example 1: Factory with Dependency Injection Pattern ===\n");

        // Simulating DI container
        Func<DatabaseConfig, BaseConnector> connectorFactory = ConnectorFactory.CreateConnector;

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
        };

        var connector = connectorFactory(config);

        try
        {
            await connector.ConnectAsync();
            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            Console.WriteLine($"✓ Created connector via DI pattern");
            Console.WriteLine($"  DatabaseName: {dbInfo.Name}, Tables: {dbInfo.Tables.Count}");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task Example2_MultiDatabaseProcessing()
    {
        Console.WriteLine("\n=== Example 2: Multi-DatabaseName Processing ===\n");

        var databases = new[]
        {
            new { Name = "Customer DatabaseName", Path = _db1Path },
            new { Name = "Order DatabaseName", Path = _db2Path }
        };

        var allSchemas = new List<string>();

        foreach (var db in databases)
        {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabasePath = db.Path,
                DatabaseName = Path.GetFileNameWithoutExtension(db.Path),
                SampleData = new SampleDataConfig { Limit = 3 }
            };

            var connector = ConnectorFactory.CreateConnector(config);

            try
            {
                await connector.ConnectAsync();
                var dbInfo = await connector.GetDatabaseInfoAsync("main");
                var database = new Database(dbInfo);

                var schema = database.ToString();
                allSchemas.Add(schema);

                Console.WriteLine($"{db.Name}:");
                Console.WriteLine($"  Tables: {database.GetTableNames().Count}");
                Console.WriteLine($"  Schema length: {schema.Length} characters");
            }
            finally
            {
                await connector.DisconnectAsync();
            }
        }

        Console.WriteLine($"\n✓ Processed {allSchemas.Count} databases");
        Console.WriteLine($"✓ Total schema size: {allSchemas.Sum(s => s.Length)} characters");
    }

    [TestMethod]
    public async Task Example3_ConfigurationBasedSelection()
    {
        Console.WriteLine("\n=== Example 3: Configuration-Based DatabaseName Selection ===\n");

        // Simulate different environment configurations
        var environments = new Dictionary<string, DatabaseConfig>
        {
            ["development"] = new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabasePath = _db1Path,
                DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
                SampleData = new SampleDataConfig { Limit = 10 }
            },
            ["staging"] = new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabasePath = _db2Path,
                DatabaseName = Path.GetFileNameWithoutExtension(_db2Path),
                SampleData = new SampleDataConfig { Limit = 5 }
            }
        };

        var currentEnv = "development";
        var config = environments[currentEnv];

        Console.WriteLine($"Environment: {currentEnv}");
        Console.WriteLine($"DatabaseName Type: {config.Type}");

        var connector = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector.ConnectAsync();
            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            Console.WriteLine($"✓ Connected to {currentEnv} database");
            Console.WriteLine($"  Tables: {dbInfo.Tables.Count}");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task Example4_GracefulFallback()
    {
        Console.WriteLine("\n=== Example 4: Graceful Fallback for Unsupported Types ===\n");

        var configsToTry = new[]
        {
            new DatabaseConfig { Host = "localhost", Port = 0, Type = DatabaseType.PostgreSql, DatabaseName = "db1" },
            new DatabaseConfig { Host = "localhost", Port = 0, Type = DatabaseType.MySql, DatabaseName = "db2" },
            new DatabaseConfig { Host = "localhost", Port = 0, Type = DatabaseType.Sqlite, DatabaseName = _db1Path }
        };

        BaseConnector? workingConnector = null;

        foreach (var config in configsToTry)
        {
            try
            {
                var connector = ConnectorFactory.CreateConnector(config);
                await connector.ConnectAsync();

                workingConnector = connector;
                Console.WriteLine($"✓ Successfully connected using {config.Type}");
                break;
            }
            catch (NotSupportedException ex)
            {
                Console.WriteLine($"⚠ {config.Type} not supported: {ex.Message.Split('.')[0]}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Failed to connect to {config.Type}: {ex.Message}");
            }
        }

        if (workingConnector != null)
        {
            try
            {
                var dbInfo = await workingConnector.GetDatabaseInfoAsync("main");
                Console.WriteLine($"\n✓ Using fallback database with {dbInfo.Tables.Count} table(s)");
            }
            finally
            {
                await workingConnector.DisconnectAsync();
            }
        }
    }

    [TestMethod]
    public async Task Example5_CachingConnectorPattern()
    {
        Console.WriteLine("\n=== Example 5: Caching Connector Pattern ===\n");

        var cache = new Dictionary<string, DatabaseInfo>();

        async Task<DatabaseInfo> GetOrFetchDatabaseInfo(DatabaseConfig config, string dbName)
        {
            var cacheKey = $"{config.Type}_{config.DatabaseName}_{dbName}";

            if (cache.TryGetValue(cacheKey, out var cached))
            {
                Console.WriteLine($"✓ Cache hit for {cacheKey}");
                return cached;
            }

            Console.WriteLine($"⚠ Cache miss for {cacheKey}, fetching...");
            var connector = ConnectorFactory.CreateConnector(config);

            try
            {
                await connector.ConnectAsync();
                var dbInfo = await connector.GetDatabaseInfoAsync(dbName);
                cache[cacheKey] = dbInfo;
                return dbInfo;
            }
            finally
            {
                await connector.DisconnectAsync();
            }
        }

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            User = "admin",
            Password = "secret",
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
            SampleData = new SampleDataConfig
            {
                Limit = 5,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };
        

        // First call - cache miss
        var info1 = await GetOrFetchDatabaseInfo(config, "main");
        Console.WriteLine($"First call: {info1.Tables.Count} tables");

        // Second call - cache hit
        var info2 = await GetOrFetchDatabaseInfo(config, "main");
        Console.WriteLine($"Second call: {info2.Tables.Count} tables");

        Assert.AreSame(info1, info2);
        Console.WriteLine("\n✓ Both calls returned the same cached instance");
    }

    [TestMethod]
    public async Task Example6_BulkSchemaExtraction()
    {
        Console.WriteLine("\n=== Example 6: Bulk Schema Extraction ===\n");

        var databasePaths = new[] { _db1Path, _db2Path };
        var schemas = new List<DatabaseInfo>();

        var tasks = databasePaths.Select(async path =>
        {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                User = "admin",
                Password = "secret",
                DatabasePath = path,
                DatabaseName = Path.GetFileNameWithoutExtension(path),
                SampleData = new SampleDataConfig
                {
                    Limit = 3,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            };

            var connector = ConnectorFactory.CreateConnector(config);

            try
            {
                await connector.ConnectAsync();
                return await connector.GetDatabaseInfoAsync("main");
            }
            finally
            {
                await connector.DisconnectAsync();
            }
        });

        schemas = (await Task.WhenAll(tasks)).ToList();

        Console.WriteLine($"✓ Extracted schemas from {schemas.Count} databases in parallel");

        foreach (var schema in schemas)
        {
            Console.WriteLine($"  - {schema.Name}: {schema.Tables.Count} table(s)");
        }
    }

    [TestMethod]
    public async Task Example7_ValidationBeforeCreation()
    {
        Console.WriteLine("\n=== Example 7: Validation Before Connector Creation ===\n");

        DatabaseConfig? config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            User = "admin",
            Password = "secret",
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        // Validation function
        bool ValidateConfig(DatabaseConfig? cfg, out string error)
        {
            error = string.Empty;

            if (cfg == null)
            {
                error = "Configuration is null";
                return false;
            }

            if (cfg.Type == DatabaseType.Sqlite && string.IsNullOrWhiteSpace(cfg.DatabasePath))
            {
                error = "SQLite requires database path";
                return false;
            }

            if (cfg.Type == DatabaseType.Sqlite && !File.Exists(cfg.DatabasePath))
            {
                error = $"Database file not found: {cfg.DatabasePath}";
                return false;
            }

            return true;
        }

        if (!ValidateConfig(config, out var validationError))
        {
            Console.WriteLine($"✗ Validation failed: {validationError}");
            Assert.Fail(validationError);
        }

        Console.WriteLine("✓ Configuration validated successfully");

        var connector = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector.ConnectAsync();
            Console.WriteLine("✓ Connector created and connected");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task Example8_RetryPattern()
    {
        Console.WriteLine("\n=== Example 8: Retry Pattern for Connection ===\n");

        async Task<BaseConnector> CreateConnectorWithRetry(
            DatabaseConfig config,
            int maxRetries = 3)
        {
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    var connector = ConnectorFactory.CreateConnector(config);
                    await connector.ConnectAsync();
                    Console.WriteLine($"✓ Connected on attempt {attempt}");
                    return connector;
                }
                catch (NotSupportedException)
                {
                    // Don't retry for unsupported types
                    throw;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠ Attempt {attempt} failed: {ex.Message}");

                    if (attempt == maxRetries)
                    {
                        throw;
                    }

                    await Task.Delay(TimeSpan.FromSeconds(1));
                }
            }

            throw new InvalidOperationException("Should not reach here");
        }

        DatabaseConfig? config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            User = "admin",
            Password = "secret",
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = await CreateConnectorWithRetry(config);

        try
        {
            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            Console.WriteLine($"✓ Retrieved database info: {dbInfo.Tables.Count} tables");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task Example9_ConnectorPooling()
    {
        Console.WriteLine("\n=== Example 9: Simple Connector Pooling ===\n");

        var pool = new Stack<BaseConnector>();
        
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            User = "admin",
            Password = "secret",
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        async Task<BaseConnector> GetConnector()
        {
            if (pool.TryPop(out var connector))
            {
                Console.WriteLine("✓ Reused connector from pool");
                return connector;
            }

            Console.WriteLine("⚠ Created new connector");
            connector = ConnectorFactory.CreateConnector(config);
            await connector.ConnectAsync();
            return connector;
        }

        void ReturnConnector(BaseConnector connector)
        {
            pool.Push(connector);
            Console.WriteLine("✓ Returned connector to pool");
        }

        // Use connector 1
        var conn1 = await GetConnector();
        var info1 = await conn1.GetDatabaseInfoAsync("main");
        Console.WriteLine($"  Query 1: {info1.Tables.Count} tables");
        ReturnConnector(conn1);

        // Use connector 2 (should reuse from pool)
        var conn2 = await GetConnector();
        var info2 = await conn2.GetDatabaseInfoAsync("main");
        Console.WriteLine($"  Query 2: {info2.Tables.Count} tables");
        ReturnConnector(conn2);

        // Cleanup pool
        while (pool.TryPop(out var connector))
        {
            await connector.DisconnectAsync();
        }

        Console.WriteLine($"\n✓ Pool cleaned up");
    }

    [TestMethod]
    public async Task Example10_TypeSafetyDemo()
    {
        Console.WriteLine("\n=== Example 10: Type Safety Demonstration ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            User = "admin",
            Password = "secret",
            DatabasePath = _db1Path,
            DatabaseName = Path.GetFileNameWithoutExtension(_db1Path),
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        // Factory returns BaseConnector (abstract base class)
        BaseConnector connector = ConnectorFactory.CreateConnector(config);
        Console.WriteLine($"✓ Factory returned: {connector.GetType().Name}");

        // All BaseConnector methods are available
        try
        {
            await connector.ConnectAsync();

            var databases = await connector.GetDatabasesAsync();
            Console.WriteLine($"✓ GetDatabasesAsync: {databases.Count} database(s)");

            var tables = await connector.GetTablesAsync("main");
            Console.WriteLine($"✓ GetTablesAsync: {tables.Count} table(s)");

            if (tables.Count > 0)
            {
                var columns = await connector.GetColumnsAsync("main", tables[0]);
                Console.WriteLine($"✓ GetColumnsAsync: {columns.Count} column(s)");
            }

            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            Console.WriteLine($"✓ GetDatabaseInfoAsync: Complete");

            Console.WriteLine("\n✓ All base methods work regardless of concrete type");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }
}
