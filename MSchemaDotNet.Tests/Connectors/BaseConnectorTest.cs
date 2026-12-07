using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors;

[TestClass]
public sealed class BaseConnectorTest
{
    private static DatabaseConfig CreateDefaultConfig()
    {
        return new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            User = "testuser",
            Password = "testpass",
            DatabaseName = "testdb",
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };
    }

    [TestMethod]
    public async Task TestConnectAndDisconnect()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        Assert.IsFalse(connector.IsConnected);

        await connector.ConnectAsync();
        Assert.IsTrue(connector.IsConnected);

        await connector.DisconnectAsync();
        Assert.IsFalse(connector.IsConnected);
    }

    [TestMethod]
    public async Task TestGetDatabases()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var databases = await connector.GetDatabasesAsync();

        Assert.IsNotNull(databases);
        Assert.IsNotEmpty(databases);
        Assert.IsTrue(databases.Contains("testdb"));
    }

    [TestMethod]
    public async Task TestGetTables()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var tables = await connector.GetTablesAsync("testdb");

        Assert.IsNotNull(tables);
        Assert.HasCount(2, tables);
        Assert.IsTrue(tables.Contains("Users"));
        Assert.IsTrue(tables.Contains("Orders"));
    }

    [TestMethod]
    public async Task TestGetColumns()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var columns = await connector.GetColumnsAsync("testdb", "Users");

        Assert.IsNotNull(columns);
        Assert.HasCount(5, columns);

        var idColumn = columns.FirstOrDefault(c => c.Name == "id");
        Assert.IsNotNull(idColumn);
        Assert.AreEqual("BIGINT", idColumn.Type);
        Assert.IsTrue(idColumn.IsPrimaryKey);

        var usernameColumn = columns.FirstOrDefault(c => c.Name == "username");
        Assert.IsNotNull(usernameColumn);
        Assert.AreEqual("VARCHAR(100)", usernameColumn.Type);
        Assert.IsFalse(usernameColumn.IsPrimaryKey);
    }


    [TestMethod]
    public async Task TestGetForeignKeysAsync()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        IReadOnlyList<ForeignKeyInfo> foreignKeys = await connector.GetForeignKeysAsync("testdb", "Orders");
        Assert.IsNotNull(foreignKeys);
        Assert.IsNotEmpty<ForeignKeyInfo>(foreignKeys);
        Assert.HasCount(1, foreignKeys);
    }


    [TestMethod]
    public async Task TestFilterColumns()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        List<string> columnNamesToFilter = new List<string> { "id", "username", "email", "nonexistent_column" };

        IReadOnlyList<string> filterColumns = await connector.FilterColumns("testdb", "Users", columnNamesToFilter);

        Assert.IsNotNull(filterColumns);
        Assert.HasCount(3, filterColumns);
        Assert.IsTrue(filterColumns.Contains("id"));
        Assert.IsTrue(filterColumns.Contains("username"));
        Assert.IsTrue(filterColumns.Contains("email"));
    }

    [TestMethod]
    public async Task TestGetSampleData()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var sampleData = await connector.GetSampleDataAsync("testdb", "Users", "username", 3);

        Assert.IsNotNull(sampleData);
        Assert.HasCount(3, sampleData);
        Assert.IsTrue(sampleData.Contains("alice"));
        Assert.IsTrue(sampleData.Contains("bob"));
        Assert.IsTrue(sampleData.Contains("charlie"));
    }

    [TestMethod]
    public async Task TestGetSampleInCsvFormatAsync()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var sampleData = await connector.GetSampleInCsvFormatAsync("testdb", "Users", 99);

        Assert.IsNotNull(sampleData);
        Assert.HasCount(4, sampleData);
        Assert.AreEqual("\"id\",\"username\",\"email\",\"profile_image\",\"bio\"", sampleData[0]);   
        Assert.AreEqual("\"1\",\"alice\",\"alice@example.com\",\"<binary data>\",\"Long bio text...\"", sampleData[1]);
        Assert.AreEqual("\"2\",\"bob\",\"bob@example.com\",\"<binary data>\",\"Another long bio...\"", sampleData[2]);
        Assert.AreEqual("\"3\",\"charlie\",\"charlie@example.com\",\"<binary data>\",\"More text...\"", sampleData[3]);

        sampleData = await connector.GetSampleInCsvFormatAsync("testdb", "Orders", 99);

        Assert.IsNotNull(sampleData);
        Assert.HasCount(4, sampleData);
        Assert.AreEqual("\"order_id\",\"user_id\",\"total\"", sampleData[0]);
        Assert.AreEqual("\"101\",\"1\",\"99.99\"", sampleData[1]);
        Assert.AreEqual("\"102\",\"2\",\"149.50\"", sampleData[2]);
        Assert.AreEqual("\"103\",\"1\",\"250.00\"", sampleData[3]);
    }


    [TestMethod]
    public async Task TestGetSampleData_WithLimit()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var sampleData = await connector.GetSampleDataAsync("testdb", "Users", "username", 2);

        Assert.IsNotNull(sampleData);
        Assert.HasCount(2, sampleData);
    }

    [TestMethod]
    public async Task TestGetColumnsForAllTables()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var tables = await connector.GetTablesAsync("testdb");
        var columnsByTable = await connector.GetColumnsForAllTablesAsync("testdb", tables);

        Assert.IsNotNull(columnsByTable);
        Assert.HasCount(2, columnsByTable);
        Assert.IsTrue(columnsByTable.ContainsKey("Users"));
        Assert.IsTrue(columnsByTable.ContainsKey("Orders"));

        var usersColumns = columnsByTable["Users"];
        Assert.HasCount(5, usersColumns);

        var ordersColumns = columnsByTable["Orders"];
        Assert.HasCount(3, ordersColumns);
    }

    [TestMethod]
    public async Task TestGetSampleDataBatch()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Users"] = new List<string> { "id", "username" },
            ["Orders"] = new List<string> { "order_id", "total" }
        };

        var sampleDataBatch = await connector.GetSampleDataBatchAsync("testdb", tableColumns, 3);

        Assert.IsNotNull(sampleDataBatch);
        Assert.HasCount(2, sampleDataBatch);

        // Check Users table
        Assert.IsTrue(sampleDataBatch.ContainsKey("Users"));
        var usersData = sampleDataBatch["Users"];
        Assert.IsTrue(usersData.ContainsKey("id"));
        Assert.IsTrue(usersData.ContainsKey("username"));
        Assert.HasCount(3, usersData["id"]);

        // Check Orders table
        Assert.IsTrue(sampleDataBatch.ContainsKey("Orders"));
        var ordersData = sampleDataBatch["Orders"];
        Assert.IsTrue(ordersData.ContainsKey("order_id"));
        Assert.IsTrue(ordersData.ContainsKey("total"));
    }

    [TestMethod]
    public async Task TestFilterColumnsForSampleData_ExcludeBinary()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new MockConnector(config);
        var columns = await connector.GetColumnsAsync("testdb", "Users");

        var filteredColumns = connector.FilterColumnsForSampleData(columns);

        Assert.IsNotNull(filteredColumns);
        // Should exclude profile_image (BLOB)
        Assert.IsFalse(filteredColumns.Any(c => c.Name == "profile_image"));
        // Should include other columns
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "id"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "username"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "bio")); // TEXT is not excluded
    }

    [TestMethod]
    public async Task TestFilterColumnsForSampleData_ExcludeText()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                ExcludeBinaryData = false,
                ExcludeTextData = true
            }
        };

        var connector = new MockConnector(config);
        var columns = await connector.GetColumnsAsync("testdb", "Users");

        var filteredColumns = connector.FilterColumnsForSampleData(columns);

        Assert.IsNotNull(filteredColumns);
        // Should exclude bio (TEXT)
        Assert.IsFalse(filteredColumns.Any(c => c.Name == "bio"));
        // Should include other columns
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "id"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "username"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "profile_image")); // BLOB is not excluded
    }

    [TestMethod]
    public async Task TestFilterColumnsForSampleData_ExcludeBoth()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                ExcludeBinaryData = true,
                ExcludeTextData = true
            }
        };

        var connector = new MockConnector(config);
        var columns = await connector.GetColumnsAsync("testdb", "Users");

        var filteredColumns = connector.FilterColumnsForSampleData(columns);

        Assert.IsNotNull(filteredColumns);
        // Should exclude both profile_image (BLOB) and bio (TEXT)
        Assert.IsFalse(filteredColumns.Any(c => c.Name == "profile_image"));
        Assert.IsFalse(filteredColumns.Any(c => c.Name == "bio"));
        // Should include other columns
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "id"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "username"));
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "email"));
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        Assert.IsNotNull(dbInfo);
        Assert.AreEqual("PostgreSql_testdb", dbInfo.Id);
        Assert.AreEqual("testdb", dbInfo.Name);
        Assert.AreEqual("testdb", dbInfo.Schema);
        Assert.HasCount(2, dbInfo.Tables);

        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);
        Assert.IsNotEmpty(usersTable.Columns);

        // Check that sample data was populated
        var usernameColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "username");
        Assert.IsNotNull(usernameColumn);
        Assert.IsNotNull(usernameColumn.Examples);
        Assert.IsNotEmpty(usernameColumn.Examples);
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo_BinaryDataExcluded()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                Limit = 3,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = new MockConnector(config);
        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);

        // profile_image (BLOB) should have no examples
        var profileImageColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "profile_image");
        Assert.IsNotNull(profileImageColumn);
        Assert.IsNotNull(profileImageColumn.Examples);
        Assert.IsEmpty(profileImageColumn.Examples);

        // username should have examples
        var usernameColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "username");
        Assert.IsNotNull(usernameColumn);
        Assert.IsNotNull(usernameColumn.Examples);
        Assert.IsNotEmpty(usernameColumn.Examples);
    }

    [TestMethod]
    public async Task TestIsBinaryType()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        Assert.IsTrue(connector.IsBinaryType("BINARY"));
        Assert.IsTrue(connector.IsBinaryType("VARBINARY"));
        Assert.IsTrue(connector.IsBinaryType("BLOB"));
        Assert.IsTrue(connector.IsBinaryType("TINYBLOB"));
        Assert.IsTrue(connector.IsBinaryType("MEDIUMBLOB"));
        Assert.IsTrue(connector.IsBinaryType("LONGBLOB"));
        Assert.IsTrue(connector.IsBinaryType("BYTEA"));
        Assert.IsTrue(connector.IsBinaryType("RAW"));
        Assert.IsTrue(connector.IsBinaryType("LONG RAW"));

        Assert.IsFalse(connector.IsBinaryType("VARCHAR"));
        Assert.IsFalse(connector.IsBinaryType("INTEGER"));
        Assert.IsFalse(connector.IsBinaryType("TEXT"));
    }

    [TestMethod]
    public async Task TestIsTextType()
    {
        var config = CreateDefaultConfig();
        var connector = new MockConnector(config);

        Assert.IsTrue(connector.IsTextType("TEXT"));
        Assert.IsTrue(connector.IsTextType("TINYTEXT"));
        Assert.IsTrue(connector.IsTextType("MEDIUMTEXT"));
        Assert.IsTrue(connector.IsTextType("LONGTEXT"));
        Assert.IsTrue(connector.IsTextType("CLOB"));
        Assert.IsTrue(connector.IsTextType("NCLOB"));

        Assert.IsFalse(connector.IsTextType("VARCHAR"));
        Assert.IsFalse(connector.IsTextType("INTEGER"));
        Assert.IsFalse(connector.IsTextType("BLOB"));
    }

    [TestMethod]
    public void TestConstructor_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => {
            _ = new MockConnector(null!);
        });
    }
}
