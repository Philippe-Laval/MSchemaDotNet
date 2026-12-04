using Microsoft.Data.Sqlite;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Practical usage examples for SqliteConnector.
/// </summary>
[TestClass]
public sealed class SqliteConnectorExamplesTest
{
    private static string? _exampleDbPath;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _exampleDbPath = Path.Combine(Path.GetTempPath(), $"examples_{Guid.NewGuid():N}.db");
        CreateExampleDatabase(_exampleDbPath);
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        if (_exampleDbPath != null && File.Exists(_exampleDbPath))
        {
            try { File.Delete(_exampleDbPath); } catch { }
        }
    }

    private static void CreateExampleDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE employees (
                id INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                department TEXT,
                salary REAL,
                hire_date TEXT
            );

            INSERT INTO employees VALUES
                (1, 'Alice Johnson', 'Engineering', 95000, '2020-01-15'),
                (2, 'Bob Smith', 'Sales', 75000, '2019-03-20'),
                (3, 'Charlie Brown', 'Engineering', 85000, '2021-06-10'),
                (4, 'Diana Prince', 'HR', 70000, '2018-11-05');

            CREATE TABLE departments (
                dept_id INTEGER PRIMARY KEY,
                dept_name TEXT UNIQUE NOT NULL,
                manager TEXT
            );

            INSERT INTO departments VALUES
                (1, 'Engineering', 'Alice Johnson'),
                (2, 'Sales', 'Bob Smith'),
                (3, 'HR', 'Diana Prince');
            """;
        command.ExecuteNonQuery();
    }

    [TestMethod]
    public async Task Example1_BasicConnection()
    {
        Console.WriteLine("\n=== Example 1: Basic Connection ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath)
        };

        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();
        Console.WriteLine("✓ Connected to database");

        var databases = await connector.GetDatabasesAsync();
        Console.WriteLine($"✓ Databases: {string.Join(", ", databases)}");

        var tables = await connector.GetTablesAsync("main");
        Console.WriteLine($"✓ Tables: {string.Join(", ", tables)}");

        await connector.DisconnectAsync();
        Console.WriteLine("✓ Disconnected");
    }

    [TestMethod]
    public async Task Example2_ExploreTableStructure()
    {
        Console.WriteLine("\n=== Example 2: Explore Table Structure ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath)
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var columns = await connector.GetColumnsAsync("main", "employees");

        Console.WriteLine("Table: employees");
        Console.WriteLine("Columns:");
        foreach (var column in columns)
        {
            var pk = column.IsPrimaryKey ? " [PRIMARY KEY]" : "";
            var nullable = column.Nullable == true ? " [NULLABLE]" : "";
            Console.WriteLine($"  - {column.Name}: {column.Type}{pk}{nullable}");
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example3_GetSampleData()
    {
        Console.WriteLine("\n=== Example 3: Get Sample Data ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath),
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var departments = await connector.GetSampleDataAsync("main", "employees", "department", 3);
        Console.WriteLine($"Department examples: {string.Join(", ", departments)}");

        var names = await connector.GetSampleDataAsync("main", "employees", "name", 3);
        Console.WriteLine($"Name examples: {string.Join(", ", names)}");

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example4_GetCompleteSchemaInfo()
    {
        Console.WriteLine("\n=== Example 4: Get Complete Schema Info ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath),
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");

        Console.WriteLine($"Database ID: {dbInfo.Id}");
        Console.WriteLine($"Database Name: {dbInfo.Name}");
        Console.WriteLine($"Total Tables: {dbInfo.Tables.Count}\n");

        foreach (var table in dbInfo.Tables)
        {
            Console.WriteLine($"Table: {table.Name}");
            foreach (var column in table.Columns)
            {
                Console.Write($"  - {column.Name} ({column.Type})");
                if (column.Examples?.Count > 0)
                {
                    Console.Write($" → Examples: [{string.Join(", ", column.Examples)}]");
                }
                Console.WriteLine();
            }
            Console.WriteLine();
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example5_UseDatabaseModel()
    {
        Console.WriteLine("\n=== Example 5: Use DatabaseName Model ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath),
            SampleData = new SampleDataConfig { Limit = 3 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");
        var database = new Database(dbInfo);

        // Query using DatabaseName model
        Console.WriteLine($"DatabaseName: {database.Name}");
        Console.WriteLine($"Tables: {string.Join(", ", database.GetTableNames())}\n");

        var employeesTable = database.GetTable("employees");
        if (employeesTable != null)
        {
            Console.WriteLine($"Table '{employeesTable.Name}' has {employeesTable.Columns.Count} columns:");

            var deptColumn = employeesTable.GetColumn("department");
            if (deptColumn != null)
            {
                Console.WriteLine($"  Column 'department':");
                Console.WriteLine($"    Type: {deptColumn.Type}");
                Console.WriteLine($"    Examples: {string.Join(", ", deptColumn.Examples ?? [])}");
            }
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example6_FormatForLLM()
    {
        Console.WriteLine("\n=== Example 6: Format for LLM ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath),
            SampleData = new SampleDataConfig { Limit = 2 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");
        var database = new Database(dbInfo);

        // Format for LLM prompt
        var formatted = database.ToString();
        Console.WriteLine(formatted);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example7_SaveSchemaToJson()
    {
        Console.WriteLine("\n=== Example 7: Save Schema to JSON ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath),
            SampleData = new SampleDataConfig { Limit = 2 }
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(dbInfo, options);

        var outputPath = Path.Combine(Path.GetTempPath(), "schema_example.json");
        await File.WriteAllTextAsync(outputPath, json);

        Console.WriteLine($"Schema saved to: {outputPath}");
        Console.WriteLine($"\nFirst 500 characters of JSON:");
        Console.WriteLine(json[..Math.Min(500, json.Length)]);
        Console.WriteLine("...");

        await connector.DisconnectAsync();

        // Cleanup
        try { File.Delete(outputPath); } catch { }
    }

    [TestMethod]
    public async Task Example8_AnalyzeSchema()
    {
        Console.WriteLine("\n=== Example 8: Analyze Schema ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath)
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");
        var database = new Database(dbInfo);

        // Analyze schema
        var totalTables = database.GetTableNames().Count;
        var totalColumns = database.Tables.Sum(t => t.Columns.Count);

        var primaryKeys = database.Tables
            .SelectMany(t => t.Columns.Where(c => c.IsPrimaryKey)
                .Select(c => new { Table = t.Name, Column = c.Name }))
            .ToList();

        var nullableColumns = database.Tables
            .SelectMany(t => t.Columns.Where(c => c.Nullable == true))
            .Count();

        var columnTypes = database.Tables
            .SelectMany(t => t.Columns)
            .GroupBy(c => c.Type)
            .OrderByDescending(g => g.Count())
            .ToList();

        Console.WriteLine($"Total Tables: {totalTables}");
        Console.WriteLine($"Total Columns: {totalColumns}");
        Console.WriteLine($"Nullable Columns: {nullableColumns}");
        Console.WriteLine($"\nPrimary Keys:");
        foreach (var pk in primaryKeys)
        {
            Console.WriteLine($"  - {pk.Table}.{pk.Column}");
        }
        Console.WriteLine($"\nColumn Type Distribution:");
        foreach (var type in columnTypes)
        {
            Console.WriteLine($"  - {type.Key}: {type.Count()}");
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example9_BatchOperations()
    {
        Console.WriteLine("\n=== Example 9: Batch Operations ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath)
        };

        var connector = new SqliteConnector(config);
        await connector.ConnectAsync();

        var tables = await connector.GetTablesAsync("main");
        Console.WriteLine($"Tables: {string.Join(", ", tables)}\n");

        // Batch get columns for all tables
        var columnsByTable = await connector.GetColumnsForAllTablesAsync("main", tables);
        Console.WriteLine("Columns per table:");
        foreach (var kvp in columnsByTable)
        {
            Console.WriteLine($"  {kvp.Key}: {kvp.Value.Count} columns");
        }

        // Batch get sample data
        var tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["employees"] = new[] { "name", "department" },
            ["departments"] = new[] { "dept_name" }
        };

        Console.WriteLine("\nBatch sample data:");
        var sampleDataBatch = await connector.GetSampleDataBatchAsync("main", tableColumns, 2);
        foreach (var tableKvp in sampleDataBatch)
        {
            Console.WriteLine($"  {tableKvp.Key}:");
            foreach (var columnKvp in tableKvp.Value)
            {
                Console.WriteLine($"    {columnKvp.Key}: [{string.Join(", ", columnKvp.Value)}]");
            }
        }

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task Example10_ErrorHandling()
    {
        Console.WriteLine("\n=== Example 10: Error Handling ===\n");

        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = _exampleDbPath,
            DatabaseName = Path.GetFileNameWithoutExtension(_exampleDbPath)
        };

        var connector = new SqliteConnector(config);

        try
        {
            await connector.ConnectAsync();
            Console.WriteLine("✓ Connected successfully");

            // Try to get data from non-existent table (should not throw)
            var badTables = await connector.GetTablesAsync("nonexistent_db");
            Console.WriteLine($"✓ Querying non-existent db returned {badTables.Count} tables");

            // Try to get columns from non-existent table
            var badColumns = await connector.GetColumnsAsync("main", "nonexistent_table");
            Console.WriteLine($"✓ Querying non-existent table returned {badColumns.Count} columns");

            // Try to get sample data from non-existent column
            var badSamples = await connector.GetSampleDataAsync("main", "employees", "nonexistent_column");
            Console.WriteLine($"✓ Querying non-existent column returned {badSamples.Count} samples");

            Console.WriteLine("\n✓ All error cases handled gracefully (no exceptions thrown)");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ Unexpected error: {ex.Message}");
        }
        finally
        {
            await connector.DisconnectAsync();
            Console.WriteLine("✓ Disconnected");
        }
    }
}
