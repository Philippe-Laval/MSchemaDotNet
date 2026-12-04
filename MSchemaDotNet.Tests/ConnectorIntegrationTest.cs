using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Tests.Connectors;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests;

/// <summary>
/// Integration tests demonstrating complete workflow with BaseConnector.
/// </summary>
[TestClass]
public sealed class ConnectorIntegrationTest
{
    [TestMethod]
    public async Task TestCompleteWorkflow_GetDatabaseInfo()
    {
        // Setup
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            User = "admin",
            Password = "secret",
            DatabaseName = "testdb",
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new MockConnector(config);

        // Connect
        await connector.ConnectAsync();
        Assert.IsTrue(connector.IsConnected);

        // Get database info
        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        Assert.IsNotNull(dbInfo);
        Assert.AreEqual("PostgreSql_testdb", dbInfo.Id);
        Assert.AreEqual("testdb", dbInfo.Name);
        Assert.HasCount(2, dbInfo.Tables);

        // Verify Users table
        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);
        Assert.IsNotEmpty(usersTable.Columns);

        // Verify sample data was populated correctly
        var idColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "id");
        Assert.IsNotNull(idColumn);
        Assert.IsNotNull(idColumn.Examples);
        Assert.IsNotEmpty(idColumn.Examples);
        Assert.AreEqual("1", idColumn.Examples[0]);

        // Verify binary data was excluded
        var profileImageColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "profile_image");
        Assert.IsNotNull(profileImageColumn);
        Assert.AreEqual(0, profileImageColumn.Examples?.Count ?? 0);

        // Verify text data was included (not excluded)
        var bioColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "bio");
        Assert.IsNotNull(bioColumn);
        Assert.IsNotNull(bioColumn.Examples);
        Assert.IsNotEmpty(bioColumn.Examples);

        // Disconnect
        await connector.DisconnectAsync();
        Assert.IsFalse(connector.IsConnected);

        // Output for visual verification
        Console.WriteLine("=== DatabaseName Info ===");
        Console.WriteLine($"ID: {dbInfo.Id}");
        Console.WriteLine($"Name: {dbInfo.Name}");
        Console.WriteLine($"Tables: {dbInfo.Tables.Count}");
        Console.WriteLine();

        foreach (var table in dbInfo.Tables)
        {
            Console.WriteLine($"Table: {table.Name}");
            Console.WriteLine($"  Columns: {table.Columns.Count}");
            foreach (var column in table.Columns)
            {
                Console.WriteLine($"    - {column.Name}: {column.Type} (Examples: {column.Examples?.Count ?? 0})");
            }
            Console.WriteLine();
        }
    }

    [TestMethod]
    public async Task TestWorkflow_WithDatabaseModel()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                Limit = 5,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new MockConnector(config);
        await connector.ConnectAsync();

        // Get database info
        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        // Create DatabaseName model
        var database = new Database(dbInfo);

        // Use DatabaseName API
        Assert.AreEqual("PostgreSql_testdb", database.Id);
        Assert.AreEqual("testdb", database.Name);
        Assert.HasCount(2, database.GetTableNames());

        var usersTable = database.GetTable("Users");
        Assert.IsNotNull(usersTable);
        Assert.AreEqual("Users", usersTable.Name);

        var idColumn = usersTable.GetColumn("id");
        Assert.IsNotNull(idColumn);
        Assert.AreEqual("BIGINT", idColumn.Type);

        // Format as string
        var formatted = database.ToString();
        Console.WriteLine("=== Formatted DatabaseName ===");
        Console.WriteLine(formatted);

        Assert.Contains("[DB_ID] testdb", formatted);
        Assert.Contains("# Table: Users", formatted);
        Assert.Contains("# Table: Orders", formatted);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_JsonSerialization()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.MySql,
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = true
            }
        };

        var connector = new MockConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        // Serialize to JSON
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(dbInfo, options);
        Console.WriteLine("=== Serialized DatabaseName Info ===");
        Console.WriteLine(json);

        Assert.IsNotNull(json);
        Assert.Contains("\"id\": \"MySql_testdb\"", json);
        Assert.Contains("\"name\": \"testdb\"", json);

        // Deserialize
        var deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
        Assert.IsNotNull(deserializedDbInfo);
        Assert.AreEqual("MySql_testdb", deserializedDbInfo.Id);
        Assert.AreEqual("testdb", deserializedDbInfo.Name);
        Assert.HasCount(2, deserializedDbInfo.Tables);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_DifferentConfigurations()
    {
        // Test with different sample data configurations
        var configs = new[]
        {
            new SampleDataConfig
            {
                Limit = 5,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            },
            new SampleDataConfig
            {
                Limit = 2,
                ExcludeBinaryData = false,
                ExcludeTextData = true
            },
            new SampleDataConfig
            {
                Limit = 1,
                ExcludeBinaryData = true,
                ExcludeTextData = true
            }
        };

        foreach (var sampleConfig in configs)
        {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 3306,
                Type = DatabaseType.MySql,
                SampleData = sampleConfig
            };

            var connector = new MockConnector(config);
            await connector.ConnectAsync();

            var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

            Assert.IsNotNull(dbInfo);
            Assert.HasCount(2, dbInfo.Tables);

            var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
            Assert.IsNotNull(usersTable);

            // Verify filtering based on configuration
            if (sampleConfig.ExcludeBinaryData)
            {
                var blobColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "profile_image");
                Assert.AreEqual(0, blobColumn?.Examples?.Count ?? 0);
            }

            if (sampleConfig.ExcludeTextData)
            {
                var textColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "bio");
                Assert.AreEqual(0, textColumn?.Examples?.Count ?? 0);
            }

            await connector.DisconnectAsync();

            Console.WriteLine($"Config: Limit={sampleConfig.Limit}, ExcludeBinary={sampleConfig.ExcludeBinaryData}, ExcludeText={sampleConfig.ExcludeTextData}");
            Console.WriteLine($"  Tables: {dbInfo.Tables.Count}");
            Console.WriteLine();
        }
    }

    [TestMethod]
    public async Task TestWorkflow_BatchOperations()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        var connector = new MockConnector(config);
        await connector.ConnectAsync();

        // Test batch column retrieval
        var tables = await connector.GetTablesAsync("testdb");
        var columnsByTable = await connector.GetColumnsForAllTablesAsync("testdb", tables);

        Assert.HasCount(2, columnsByTable);
        Assert.IsTrue(columnsByTable.ContainsKey("Users"));
        Assert.IsTrue(columnsByTable.ContainsKey("Orders"));

        // Test batch sample data retrieval
        var tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Users"] = new List<string> { "id", "username", "email" },
            ["Orders"] = new List<string> { "order_id", "total" }
        };

        var sampleDataBatch = await connector.GetSampleDataBatchAsync("testdb", tableColumns, 3);

        Assert.HasCount(2, sampleDataBatch);

        var usersData = sampleDataBatch["Users"];
        Assert.HasCount(3, usersData);
        Assert.IsTrue(usersData.ContainsKey("id"));
        Assert.IsTrue(usersData.ContainsKey("username"));
        Assert.IsTrue(usersData.ContainsKey("email"));

        var ordersData = sampleDataBatch["Orders"];
        Assert.HasCount(2, ordersData);
        Assert.IsTrue(ordersData.ContainsKey("order_id"));
        Assert.IsTrue(ordersData.ContainsKey("total"));

        Console.WriteLine("=== Batch Sample Data ===");
        foreach (var tableKvp in sampleDataBatch)
        {
            Console.WriteLine($"Table: {tableKvp.Key}");
            foreach (var columnKvp in tableKvp.Value)
            {
                Console.WriteLine($"  Column: {columnKvp.Key} - Examples: {string.Join(", ", columnKvp.Value)}");
            }
            Console.WriteLine();
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_ListAllDatabases()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        await connector.ConnectAsync();

        var databases = await connector.GetDatabasesAsync();

        Assert.IsNotNull(databases);
        Assert.IsNotEmpty(databases);

        Console.WriteLine("=== Available Databases ===");
        foreach (var db in databases)
        {
            Console.WriteLine($"- {db}");

            var tables = await connector.GetTablesAsync(db);
            Console.WriteLine($"  Tables: {string.Join(", ", tables)}");
        }

        await connector.DisconnectAsync();
    }
}
