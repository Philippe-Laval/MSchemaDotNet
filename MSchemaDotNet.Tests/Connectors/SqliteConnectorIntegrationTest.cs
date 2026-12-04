using Microsoft.Data.Sqlite;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Integration tests for SqliteConnector demonstrating complete workflows.
/// </summary>
[TestClass]
public sealed class SqliteConnectorIntegrationTest
{
    private static string? _testDatabasePath;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _testDatabasePath = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid():N}.db");
        CreateTestDatabase(_testDatabasePath);
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        if (_testDatabasePath != null && File.Exists(_testDatabasePath))
        {
            try
            {
                File.Delete(_testDatabasePath);
            }
            catch
            {
                // Ignore
            }
        }
    }

    private static void CreateTestDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();

        using var command = connection.CreateCommand();

        // Create a more complex schema
        command.CommandText = """
            CREATE TABLE Customers (
                customer_id INTEGER PRIMARY KEY AUTOINCREMENT,
                first_name TEXT NOT NULL,
                last_name TEXT NOT NULL,
                email TEXT UNIQUE,
                phone TEXT,
                address TEXT,
                created_at TEXT DEFAULT CURRENT_TIMESTAMP
            )
            """;
        command.ExecuteNonQuery();

        command.CommandText = """
            CREATE TABLE Orders (
                order_id INTEGER PRIMARY KEY AUTOINCREMENT,
                customer_id INTEGER NOT NULL,
                order_date TEXT NOT NULL,
                total_amount REAL NOT NULL,
                status TEXT CHECK(status IN ('pending', 'processing', 'shipped', 'delivered')),
                FOREIGN KEY (customer_id) REFERENCES Customers(customer_id)
            )
            """;
        command.ExecuteNonQuery();

        command.CommandText = """
            CREATE TABLE OrderItems (
                item_id INTEGER PRIMARY KEY AUTOINCREMENT,
                order_id INTEGER NOT NULL,
                product_name TEXT NOT NULL,
                quantity INTEGER NOT NULL,
                price REAL NOT NULL,
                FOREIGN KEY (order_id) REFERENCES Orders(order_id)
            )
            """;
        command.ExecuteNonQuery();

        // Insert sample data
        command.CommandText = """
            INSERT INTO Customers (first_name, last_name, email, phone) VALUES
                ('John', 'Doe', 'john.doe@example.com', '555-1234'),
                ('Jane', 'Smith', 'jane.smith@example.com', '555-5678'),
                ('Bob', 'Johnson', 'bob.j@example.com', '555-9012'),
                ('Alice', 'Williams', 'alice.w@example.com', '555-3456')
            """;
        command.ExecuteNonQuery();

        command.CommandText = """
            INSERT INTO Orders (customer_id, order_date, total_amount, status) VALUES
                (1, '2024-01-15', 150.00, 'delivered'),
                (1, '2024-02-20', 299.99, 'shipped'),
                (2, '2024-01-25', 75.50, 'delivered'),
                (3, '2024-03-01', 500.00, 'processing'),
                (4, '2024-03-10', 125.00, 'pending')
            """;
        command.ExecuteNonQuery();

        command.CommandText = """
            INSERT INTO OrderItems (order_id, product_name, quantity, price) VALUES
                (1, 'Laptop', 1, 999.99),
                (1, 'Mouse', 2, 29.99),
                (2, 'Monitor', 1, 299.99),
                (3, 'Keyboard', 1, 79.99),
                (4, 'Headphones', 2, 150.00),
                (5, 'Webcam', 1, 89.99)
            """;
        command.ExecuteNonQuery();
    }

    [TestMethod]
    public async Task TestCompleteWorkflow_GetDatabaseInfo()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig
            {
                Limit = 5,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");

        Assert.IsNotNull(dbInfo);
        Assert.AreEqual("Sqlite_main", dbInfo.Id);
        Assert.HasCount(3, dbInfo.Tables);

        // Verify Customers table
        var customersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Customers");
        Assert.IsNotNull(customersTable);
        Assert.HasCount(7, customersTable.Columns);

        var emailColumn = customersTable.Columns.FirstOrDefault(c => c.Name == "email");
        Assert.IsNotNull(emailColumn);
        Assert.IsNotNull(emailColumn.Examples);
        Assert.IsNotEmpty(emailColumn.Examples);
        Console.WriteLine($"Email examples: {string.Join(", ", emailColumn.Examples)}");

        // Verify Orders table
        var ordersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Orders");
        Assert.IsNotNull(ordersTable);

        var statusColumn = ordersTable.Columns.FirstOrDefault(c => c.Name == "status");
        Assert.IsNotNull(statusColumn);
        Assert.IsNotNull(statusColumn.Examples);
        Assert.IsNotEmpty(statusColumn.Examples);
        Console.WriteLine($"Status examples: {string.Join(", ", statusColumn.Examples)}");

        await connector.DisconnectAsync();

        Console.WriteLine($"\n=== DatabaseName Info ===");
        Console.WriteLine($"ID: {dbInfo.Id}");
        Console.WriteLine($"Tables: {dbInfo.Tables.Count}");
        foreach (var table in dbInfo.Tables)
        {
            Console.WriteLine($"  - {table.Name} ({table.Columns.Count} columns)");
        }
    }

    [TestMethod]
    public async Task TestWorkflow_WithDatabaseModel()
    {
        var config = new DatabaseConfig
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
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");
        var database = new Database(dbInfo);

        // Use DatabaseName model API
        Assert.AreEqual("Sqlite_main", database.Id);
        Assert.AreEqual("main", database.Name);

        var tableNames = database.GetTableNames();
        Assert.HasCount(3, tableNames);
        Assert.IsTrue(tableNames.Contains("Customers"));
        Assert.IsTrue(tableNames.Contains("Orders"));
        Assert.IsTrue(tableNames.Contains("OrderItems"));

        var customersTable = database.GetTable("Customers");
        Assert.IsNotNull(customersTable);

        var emailColumn = customersTable.GetColumn("email");
        Assert.IsNotNull(emailColumn);
        Assert.AreEqual("TEXT", emailColumn.Type);

        // Format for LLM
        var formatted = database.ToString();
        Console.WriteLine("\n=== Formatted DatabaseName Schema ===");
        Console.WriteLine(formatted);

        Assert.Contains("[DB_ID] main", formatted);
        Assert.Contains("# Table: Customers", formatted);
        Assert.Contains("# Table: Orders", formatted);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_JsonSerialization()
    {
        var config = new DatabaseConfig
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
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");

        // Serialize to JSON
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(dbInfo, options);
        Console.WriteLine("\n=== Serialized DatabaseName Schema ===");
        Console.WriteLine(json);

        Assert.IsNotNull(json);
        Assert.Contains("\"id\": \"Sqlite_main\"", json);
        Assert.Contains("\"name\": \"main\"", json);
        Assert.Contains("Customers", json);

        // Deserialize and verify
        var deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
        Assert.IsNotNull(deserializedDbInfo);
        Assert.AreEqual("Sqlite_main", deserializedDbInfo.Id);
        Assert.HasCount(3, deserializedDbInfo.Tables);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_SaveAndLoadSchema()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");

        // Save to file
        var schemaPath = Path.Combine(Path.GetTempPath(), $"schema_{Guid.NewGuid():N}.json");
        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(dbInfo, options);
            await File.WriteAllTextAsync(schemaPath, json);

            Console.WriteLine($"Schema saved to: {schemaPath}");

            // Load from file
            var loadedJson = await File.ReadAllTextAsync(schemaPath);
            var loadedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(loadedJson, options);

            Assert.IsNotNull(loadedDbInfo);
            Assert.AreEqual(dbInfo.Id, loadedDbInfo.Id);
            Assert.HasCount(dbInfo.Tables.Count, loadedDbInfo.Tables);

            // Use loaded schema
            var database = new Database(loadedDbInfo);
            var formatted = database.ToString();

            Console.WriteLine("\n=== Loaded and Formatted Schema ===");
            Console.WriteLine(formatted);
        }
        finally
        {
            if (File.Exists(schemaPath))
            {
                File.Delete(schemaPath);
            }

            await connector.DisconnectAsync();
        }
    }

    [TestMethod]
    public async Task TestWorkflow_AnalyzeSchema()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath)
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");
        var database = new Database(dbInfo);

        // Analyze schema
        var totalTables = database.GetTableNames().Count;
        var totalColumns = database.Tables.Sum(t => t.Columns.Count);

        var primaryKeyColumns = database.Tables
            .SelectMany(t => t.Columns)
            .Where(c => c.IsPrimaryKey)
            .Select(c => c.Name)
            .ToList();

        var nullableColumns = database.Tables
            .SelectMany(t => t.Columns)
            .Where(c => c.Nullable == true)
            .Count();

        Console.WriteLine("\n=== Schema Analysis ===");
        Console.WriteLine($"Total Tables: {totalTables}");
        Console.WriteLine($"Total Columns: {totalColumns}");
        Console.WriteLine($"Primary Key Columns: {string.Join(", ", primaryKeyColumns)}");
        Console.WriteLine($"Nullable Columns: {nullableColumns}");

        Assert.AreEqual(3, totalTables);
        Assert.IsGreaterThan(0, totalColumns);
        Assert.IsGreaterThan(0, primaryKeyColumns.Count);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_FilteredSampleData()
    {
        // Test with TEXT exclusion
        var config = new DatabaseConfig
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
                ExcludeTextData = true
            }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");

        var customersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Customers");
        Assert.IsNotNull(customersTable);

        // TEXT columns should have no examples
        var addressColumn = customersTable.Columns.FirstOrDefault(c => c.Name == "address");
        if (addressColumn != null && addressColumn.Type.Contains("TEXT", StringComparison.OrdinalIgnoreCase))
        {
            Assert.AreEqual(0, addressColumn.Examples?.Count ?? 0);
        }

        // Non-TEXT columns should have examples
        var customerIdColumn = customersTable.Columns.FirstOrDefault(c => c.Name == "customer_id");
        Assert.IsNotNull(customerIdColumn);
        Assert.IsNotNull(customerIdColumn.Examples);
        Assert.IsNotEmpty(customerIdColumn.Examples);

        Console.WriteLine("\n=== Filtered Sample Data ===");
        foreach (var column in customersTable.Columns)
        {
            Console.WriteLine($"{column.Name} ({column.Type}): {column.Examples?.Count ?? 0} examples");
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestWorkflow_PerformanceTest()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _testDatabasePath,
            DatabaseName = Path.GetFileNameWithoutExtension(_testDatabasePath),
            SampleData = new SampleDataConfig { Limit = 5 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var dbInfo = await connector.GetDatabaseInfoAsync(config.DatabaseName ?? "main");

        stopwatch.Stop();

        Console.WriteLine($"\n=== Performance Test ===");
        Console.WriteLine($"Time to get database info: {stopwatch.ElapsedMilliseconds}ms");
        Console.WriteLine($"Tables: {dbInfo.Tables.Count}");
        Console.WriteLine($"Total columns: {dbInfo.Tables.Sum(t => t.Columns.Count)}");
        Console.WriteLine($"Total examples: {dbInfo.Tables.Sum(t => t.Columns.Sum(c => c.Examples?.Count ?? 0))}");

        // Should be reasonably fast for small database
        Assert.IsLessThan(5000, stopwatch.ElapsedMilliseconds); // Less than 5 seconds

        await connector.DisconnectAsync();
    }
}
