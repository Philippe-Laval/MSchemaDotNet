using Microsoft.Data.Sqlite;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Integration tests demonstrating ConnectorFactory usage in real scenarios.
/// </summary>
[TestClass]
public sealed class ConnectorFactoryIntegrationTest
{
    private static string? _testDatabasePath;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _testDatabasePath = Path.Combine(Path.GetTempPath(), $"factory_test_{Guid.NewGuid():N}.db");
        CreateTestDatabase(_testDatabasePath);
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        if (_testDatabasePath != null && File.Exists(_testDatabasePath))
        {
            try { File.Delete(_testDatabasePath); } catch { }
        }
    }

    private static void CreateTestDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE products (
                id INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                price REAL
            );

            INSERT INTO products VALUES
                (1, 'Widget A', 9.99),
                (2, 'Widget B', 19.99),
                (3, 'Widget C', 29.99);
            """;
        command.ExecuteNonQuery();
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_GetDatabaseInfo()
    {
        Console.WriteLine("\n=== Factory Workflow: Get DatabaseName Info ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        // Create connector using factory
        var connector = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector.ConnectAsync();
            Console.WriteLine("✓ Connected using factory-created connector");

            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            Console.WriteLine($"✓ Retrieved database info: {dbInfo.Tables.Count} tables");

            Assert.IsNotNull(dbInfo);
            Assert.HasCount(1, dbInfo.Tables);
            Assert.AreEqual("products", dbInfo.Tables[0].Name);

            Console.WriteLine($"\nDatabase: {dbInfo.Name}");
            foreach (var table in dbInfo.Tables)
            {
                Console.WriteLine($"  Table: {table.Name} ({table.Columns.Count} columns)");
            }
        }
        finally
        {
            await connector.DisconnectAsync();
            Console.WriteLine("✓ Disconnected");
        }
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_WithDatabaseModel()
    {
        Console.WriteLine("\n=== Factory Workflow: With DatabaseName Model ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        var connector = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector.ConnectAsync();

            var dbInfo = await connector.GetDatabaseInfoAsync("main");
            var database = new Database(dbInfo);

            Console.WriteLine($"Database ID: {database.Id}");
            Console.WriteLine($"Table count: {database.GetTableNames().Count}");

            var productsTable = database.GetTable("products");
            Assert.IsNotNull(productsTable);

            var priceColumn = productsTable.GetColumn("price");
            Assert.IsNotNull(priceColumn);
            Assert.IsNotNull(priceColumn.Examples);
            Assert.IsNotEmpty(priceColumn.Examples);

            Console.WriteLine($"\nPrice examples: {string.Join(", ", priceColumn.Examples)}");

            // Format for LLM
            var formatted = database.ToString();
            Console.WriteLine($"\nFormatted schema:\n{formatted}");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_JsonRoundTrip()
    {
        Console.WriteLine("\n=== Factory Workflow: JSON Round Trip ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig { Limit = 2 }
        };

        var connector = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector.ConnectAsync();
            var dbInfo = await connector.GetDatabaseInfoAsync("main");

            // Serialize
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(dbInfo, options);
            Console.WriteLine("Serialized database info:");
            Console.WriteLine(json.Length > 200 ? json[..200] + "..." : json);

            // Deserialize
            var deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
            Assert.IsNotNull(deserializedDbInfo);
            Assert.AreEqual(dbInfo.Id, deserializedDbInfo.Id);
            Assert.HasCount(dbInfo.Tables.Count, deserializedDbInfo.Tables);

            Console.WriteLine($"\n✓ Round trip successful");
            Console.WriteLine($"  Original tables: {dbInfo.Tables.Count}");
            Console.WriteLine($"  Deserialized tables: {deserializedDbInfo.Tables.Count}");
        }
        finally
        {
            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_DifferentConfigs()
    {
        Console.WriteLine("\n=== Factory Workflow: Different Configs ===\n");

        var configs = new[]
        {
            new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabasePath = _testDatabasePath,
                DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
                SampleData = new SampleDataConfig
                {
                    Limit = 1,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            },
            new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabasePath = _testDatabasePath,
                DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
                SampleData = new SampleDataConfig
                {
                    Limit = 5,
                    ExcludeBinaryData = false,
                    ExcludeTextData = false
                }
            }
        };

        foreach (var config in configs)
        {
            var connector = ConnectorFactory.CreateConnector(config);

            try
            {
                await connector.ConnectAsync();
                var dbInfo = await connector.GetDatabaseInfoAsync("main");

                Console.WriteLine($"Config - Limit: {config.SampleData?.Limit}");
                Console.WriteLine($"  Tables: {dbInfo.Tables.Count}");

                var table = dbInfo.Tables[0];
                var column = table.Columns.FirstOrDefault(c => c.Name == "price");
                if (column != null)
                {
                    Console.WriteLine($"  Price examples count: {column.Examples?.Count ?? 0}");
                }
            }
            finally
            {
                await connector.DisconnectAsync();
            }

            Console.WriteLine();
        }
    }

    [TestMethod]
    public void TestFactoryWorkflow_ErrorHandling()
    {
        Console.WriteLine("\n=== Factory Workflow: Error Handling ===\n");

        // Test null config
        try
        {
            var connector = ConnectorFactory.CreateConnector(null!);
            Assert.Fail("Should have thrown ArgumentNullException");
        }
        catch (ArgumentNullException ex)
        {
            Console.WriteLine($"✓ Caught expected exception for null config: {ex.GetType().Name}");
        }
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_MultipleConnectors()
    {
        Console.WriteLine("\n=== Factory Workflow: Multiple Connectors ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath)
        };

        // Create multiple independent connectors
        var connector1 = ConnectorFactory.CreateConnector(config);
        var connector2 = ConnectorFactory.CreateConnector(config);

        try
        {
            await connector1.ConnectAsync();
            await connector2.ConnectAsync();

            Console.WriteLine("✓ Both connectors connected independently");

            var dbInfo1 = await connector1.GetDatabaseInfoAsync("main");
            var dbInfo2 = await connector2.GetDatabaseInfoAsync("main");

            Assert.HasCount(dbInfo1.Tables.Count, dbInfo2.Tables);
            Console.WriteLine($"✓ Both connectors retrieved same data ({dbInfo1.Tables.Count} tables)");
        }
        finally
        {
            await connector1.DisconnectAsync();
            await connector2.DisconnectAsync();
            Console.WriteLine("✓ Both connectors disconnected");
        }
    }

    [TestMethod]
    public async Task TestFactoryWorkflow_RealWorldScenario()
    {
        Console.WriteLine("\n=== Factory Workflow: Real World Scenario ===\n");

        // Simulating a real-world scenario where database config comes from configuration
        var databaseConfigs = new[]
        {
            new
            {
                Name = "Production SQLite",
                Config = new DatabaseConfig
                {
                    Host = "localhost",
                    Port = 0,
                    Type = DatabaseType.Sqlite,
                    DatabasePath = _testDatabasePath,
                    DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
                    SampleData = new SampleDataConfig
                    {
                        Limit = 3,
                        ExcludeBinaryData = true,
                        ExcludeTextData = false
                    }
                }
            }
        };

        foreach (var dbConfig in databaseConfigs)
        {
            Console.WriteLine($"Processing: {dbConfig.Name}");

            BaseConnector connector;
            try
            {
                connector = ConnectorFactory.CreateConnector(dbConfig.Config);
            }
            catch (NotSupportedException ex)
            {
                Console.WriteLine($"  ⚠ Skipped: {ex.Message}");
                continue;
            }

            try
            {
                await connector.ConnectAsync();
                Console.WriteLine($"  ✓ Connected to {dbConfig.Config.Type}");

                var databases = await connector.GetDatabasesAsync();
                Console.WriteLine($"  ✓ Found {databases.Count} database(s)");

                foreach (var db in databases)
                {
                    var dbInfo = await connector.GetDatabaseInfoAsync(db);
                    Console.WriteLine($"  ✓ Database '{db}': {dbInfo.Tables.Count} table(s)");

                    // Use the database model
                    var database = new Database(dbInfo);
                    var schema = database.ToString();
                    Console.WriteLine($"  ✓ Generated schema: {schema.Length} characters");
                }
            }
            finally
            {
                await connector.DisconnectAsync();
                Console.WriteLine($"  ✓ Disconnected");
            }

            Console.WriteLine();
        }
    }
}
