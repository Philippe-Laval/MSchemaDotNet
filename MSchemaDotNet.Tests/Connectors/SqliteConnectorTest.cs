using Microsoft.Data.Sqlite;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors;

[TestClass]
public sealed class SqliteConnectorTest
{
    private static string? _testDatabasePath;

    [TestInitialize]
    public void TestInitialize()
    {
        // Runs before each test

        // Create a temporary database for testing
        //_testDatabasePath = Path.Combine(Path.GetTempPath(), $"test_sqlite_{Guid.NewGuid():N}.db");
        _testDatabasePath = Path.Combine(@"C:\Test", $"test_sqlite_{Guid.NewGuid():N}.db");
        CreateTestDatabase(_testDatabasePath);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        // Runs after each test

        // Delete the temporary database
        if (_testDatabasePath != null && File.Exists(_testDatabasePath))
        {
            try
            {
                File.Delete(_testDatabasePath);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        
    }

    private static void CreateTestDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();

        using var command = connection.CreateCommand();

        // Create Types table
        command.CommandText = """
            CREATE TABLE Types (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        // Insert sample data into Types
        command.CommandText = """
            INSERT INTO Types (Id, Name) VALUES
                (1, 'Type1'),
                (2, 'Type2'),
                (3, 'Type3'),
                (4, 'Type4')
            """;
        command.ExecuteNonQuery();

        // Create Assets table
        command.CommandText = """
            CREATE TABLE Assets (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                TypeId INTEGER NOT NULL,
                FOREIGN KEY (TypeId) REFERENCES Types(Id)
            );
            """;
        command.ExecuteNonQuery();

        // Insert sample data into Assets
        command.CommandText = """
            INSERT INTO Assets (Id, Name, TypeId) VALUES
                (1, 'Asset1', 1),
                (2, 'Asset2', 2),
                (3, 'Asset3', 3),
                (4, 'Asset4', 4)
            """;
        command.ExecuteNonQuery();

        // Create Users table
        command.CommandText = """
            CREATE TABLE Users (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                username TEXT NOT NULL,
                email TEXT,
                age INTEGER,
                bio TEXT,
                avatar BLOB,
                created_at TEXT DEFAULT CURRENT_TIMESTAMP
            )
            """;
        command.ExecuteNonQuery();

        // Create Products table
        command.CommandText = """
            CREATE TABLE Products (
                product_id INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                price REAL NOT NULL,
                description TEXT,
                stock INTEGER DEFAULT 0
            )
            """;
        command.ExecuteNonQuery();

        // Insert sample data into Users
        command.CommandText = """
            INSERT INTO Users (username, email, age, bio) VALUES
                ('alice', 'alice@example.com', 25, 'Software engineer'),
                ('bob', 'bob@example.com', 30, 'Product manager'),
                ('charlie', 'charlie@example.com', 28, 'Designer'),
                ('david', 'david@example.com', 35, 'Data scientist')
            """;
        command.ExecuteNonQuery();

        // Insert sample data into Products
        command.CommandText = """
            INSERT INTO Products (product_id, name, price, description, stock) VALUES
                (1, 'Laptop', 999.99, 'High-performance laptop', 10),
                (2, 'Mouse', 29.99, 'Wireless mouse', 50),
                (3, 'Keyboard', 79.99, 'Mechanical keyboard', 30),
                (4, 'Monitor', 299.99, '27-inch monitor', 15)
            """;
        command.ExecuteNonQuery();
    }

    private static DatabaseConfig CreateConfig()
    {
        return new DatabaseConfig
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
    }

    [TestMethod]
    public async Task TestConnect_Success()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();
        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestConnect_NoDatabasePath()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () => {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 0,
                Type = DatabaseType.Sqlite,
                DatabaseName = null,
                DatabasePath = null,
            };

            var connector = new SqliteConnector(config);
            await connector.ConnectAsync();
        });
    }

    [TestMethod]
    public async Task TestGetDatabases()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var databases = await connector.GetDatabasesAsync();

        Assert.IsNotNull(databases);
        Assert.HasCount(1, databases);
        Assert.AreEqual(_testDatabasePath, databases[0]);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetTables()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var tables = await connector.GetTablesAsync("main");

        Assert.IsNotNull(tables);
        Assert.HasCount(4, tables);
        Assert.IsTrue(tables.Contains("Types"));
        Assert.IsTrue(tables.Contains("Assets"));
        Assert.IsTrue(tables.Contains("Users"));
        Assert.IsTrue(tables.Contains("Products"));
        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetColumns()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var columns = await connector.GetColumnsAsync("main", "Users");

        Assert.IsNotNull(columns);
        Assert.HasCount(7, columns);

        var idColumn = columns.FirstOrDefault(c => c.Name == "id");
        Assert.IsNotNull(idColumn);
        Assert.AreEqual("INTEGER", idColumn.Type);
        Assert.IsTrue(idColumn.IsPrimaryKey);
        Assert.IsTrue(idColumn.Nullable ?? false);

        var usernameColumn = columns.FirstOrDefault(c => c.Name == "username");
        Assert.IsNotNull(usernameColumn);
        Assert.AreEqual("TEXT", usernameColumn.Type);
        Assert.IsFalse(usernameColumn.IsPrimaryKey);
        Assert.IsFalse(usernameColumn.Nullable ?? true);

        var emailColumn = columns.FirstOrDefault(c => c.Name == "email");
        Assert.IsNotNull(emailColumn);
        Assert.IsTrue(emailColumn.Nullable ?? false);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetSampleData()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var sampleData = await connector.GetSampleDataAsync("main", "Users", "username", 3);

        Assert.IsNotNull(sampleData);
        Assert.IsNotEmpty(sampleData);
        Assert.IsLessThanOrEqualTo(3, sampleData.Count);
        Assert.IsTrue(sampleData.Contains("alice"));

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetSampleInCsvFormatAsync()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var sampleData = await connector.GetSampleInCsvFormatAsync("main", "Users", 3);

        Assert.IsNotNull(sampleData);
        Assert.IsNotEmpty(sampleData);
        Assert.IsLessThanOrEqualTo(4, sampleData.Count);
        Assert.AreEqual("\"id\",\"username\",\"email\",\"age\",\"bio\",\"avatar\",\"created_at\"", sampleData[0]);
        // Does not compare the time stamp of creation which depends on the unit test
        Assert.Contains("\"1\",\"alice\",\"alice@example.com\",\"25\",\"Software engineer\",\"null\"", sampleData[1]);
        Assert.Contains("\"2\",\"bob\",\"bob@example.com\",\"30\",\"Product manager\",\"null\"", sampleData[2]);
        Assert.Contains("\"3\",\"charlie\",\"charlie@example.com\",\"28\",\"Designer\",\"null\"", sampleData[3]);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetSampleData_WithLimit()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var sampleData = await connector.GetSampleDataAsync("main", "Users", "username", 2);

        Assert.IsNotNull(sampleData);
        Assert.IsLessThanOrEqualTo(2, sampleData.Count);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetColumnsForAllTables()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var tables = await connector.GetTablesAsync("main");
        var columnsByTable = await connector.GetColumnsForAllTablesAsync("main", tables);

        Assert.IsNotNull(columnsByTable);
        Assert.HasCount(4, columnsByTable);

        var typesColumns = columnsByTable["Types"];
        Assert.IsNotNull(typesColumns);
        Assert.HasCount(2, typesColumns);

        var assetsColumns = columnsByTable["Assets"];
        Assert.IsNotNull(assetsColumns);
        Assert.HasCount(3, assetsColumns);

        var usersColumns = columnsByTable["Users"];
        Assert.IsNotNull(usersColumns);
        Assert.HasCount(7, usersColumns);

        var productsColumns = columnsByTable["Products"];
        Assert.IsNotNull(productsColumns);
        Assert.HasCount(5, productsColumns);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetSampleDataBatch()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Users"] = new List<string> { "id", "username", "email" },
            ["Products"] = new List<string> { "product_id", "name" }
        };

        var sampleDataBatch = await connector.GetSampleDataBatchAsync("main", tableColumns, 3);

        Assert.IsNotNull(sampleDataBatch);
        Assert.HasCount(2, sampleDataBatch);

        var usersData = sampleDataBatch["Users"];
        Assert.IsTrue(usersData.ContainsKey("id"));
        Assert.IsTrue(usersData.ContainsKey("username"));
        Assert.IsNotEmpty(usersData["username"]);

        var productsData = sampleDataBatch["Products"];
        Assert.IsTrue(productsData.ContainsKey("product_id"));
        Assert.IsTrue(productsData.ContainsKey("name"));
        Assert.IsNotEmpty(productsData["name"]);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var dbInfo = await connector.GetDatabaseInfoAsync("main");

        Assert.IsNotNull(dbInfo);
        Assert.AreEqual("Sqlite_main", dbInfo.Id);
        Assert.AreEqual("main", dbInfo.Name);
        Assert.HasCount(4, dbInfo.Tables);

        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);
        Assert.HasCount(7, usersTable.Columns);

        // Verify sample data was populated (excluding binary)
        var usernameColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "username");
        Assert.IsNotNull(usernameColumn);
        Assert.IsNotNull(usernameColumn.Examples);
        Assert.IsNotEmpty(usernameColumn.Examples);

        // Verify binary column was excluded from sample data
        var avatarColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "avatar");
        Assert.IsNotNull(avatarColumn);
        Assert.AreEqual(0, avatarColumn.Examples?.Count ?? 0);

        await connector.DisconnectAsync();

        var mSchema = new MSchema(dbInfo);
        var mschemaStr = mSchema.ToString();
        Assert.IsNotNull(mschemaStr);

        // Columns with sample data should have examples in the MSchema string representation
        Assert.Contains("(bio: TEXT, Examples: [Software engineer, Product manager, Designer])", mschemaStr);
        // Binary columns should not have examples in the MSchema string representation
        Assert.Contains("(avatar: BLOB)", mschemaStr);
        // Foreign key relationship should be present in the MSchema string representation
        Assert.Contains("Assets.TypeId=Types.Id", mschemaStr);
    }

    [TestMethod]
    public async Task TestGetTables_NotConnected()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () => {
            var config = CreateConfig();
            var connector = new SqliteConnector(config);

            // Don't connect
            await connector.GetTablesAsync("main");
        });
    }

    [TestMethod]
    public async Task TestDisconnect_MultipleTimes()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();
        await connector.DisconnectAsync();
        await connector.DisconnectAsync(); // Should not throw

#pragma warning disable MSTEST0032 // La condition d’assertion est toujours vraie
        // No exception means success
        Assert.IsTrue(true);
#pragma warning restore MSTEST0032 // La condition d’assertion est toujours vraie
    }

    [TestMethod]
    public async Task TestGetSampleData_InvalidColumn()
    {
        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var sampleData = await connector.GetSampleDataAsync("main", "Users", "nonexistent_column", 3);

        // Should return empty array, not throw
        Assert.IsNotNull(sampleData);
        Assert.IsEmpty(sampleData);

        await connector.DisconnectAsync();
    }

    [TestMethod]
    public async Task TestGetColumns_SpecialCharacters()
    {
        // Create a table with special characters in column names
        using var connection = new SqliteConnection($"Data Source={_testDatabasePath}");
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS "Special""Table" (
                "id" INTEGER PRIMARY KEY,
                "column with spaces" TEXT,
                "column-with-dashes" TEXT
            )
            """;
        await command.ExecuteNonQueryAsync();

        var config = CreateConfig();
        var connector = new SqliteConnector(config);

        await connector.ConnectAsync();

        var columns = await connector.GetColumnsAsync("main", "Special\"Table");

        Assert.IsNotNull(columns);
        Assert.IsGreaterThanOrEqualTo(3, columns.Count);

        await connector.DisconnectAsync();
    }
}
