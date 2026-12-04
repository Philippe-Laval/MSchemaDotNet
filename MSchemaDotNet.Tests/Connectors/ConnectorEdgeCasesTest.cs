using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Edge case and error handling tests for BaseConnector.
/// </summary>
[TestClass]
public sealed class ConnectorEdgeCasesTest
{
    [TestMethod]
    public async Task TestGetTablesAsync_NonExistentDatabase()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var tables = await connector.GetTablesAsync("nonexistent_db");

        Assert.IsNotNull(tables);
        Assert.IsEmpty(tables);
    }

    [TestMethod]
    public async Task TestGetColumnsAsync_NonExistentTable()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var columns = await connector.GetColumnsAsync("testdb", "NonExistentTable");

        Assert.IsNotNull(columns);
        Assert.IsEmpty(columns);
    }

    [TestMethod]
    public async Task TestGetSampleDataAsync_NonExistentColumn()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var sampleData = await connector.GetSampleDataAsync("testdb", "Users", "nonexistent_column");

        Assert.IsNotNull(sampleData);
        Assert.IsEmpty(sampleData);
    }

    [TestMethod]
    public async Task TestFilterColumnsForSampleData_NoConfig()
    {
        // No SampleData config means use defaults
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = null // No config
        };

        var connector = new MockConnector(config);
        var columns = await connector.GetColumnsAsync("testdb", "Users");

        var filteredColumns = connector.FilterColumnsForSampleData(columns);

        Assert.IsNotNull(filteredColumns);
        // Default: exclude binary (true), exclude text (false)
        Assert.IsFalse(filteredColumns.Any(c => c.Name == "profile_image")); // BLOB excluded
        Assert.IsTrue(filteredColumns.Any(c => c.Name == "bio")); // TEXT included
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo_EmptyDatabase()
    {
        // Create a connector with a database that has no tables
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var dbInfo = await connector.GetDatabaseInfoAsync("nonexistent_db");

        Assert.IsNotNull(dbInfo);
        Assert.AreEqual("PostgreSql_nonexistent_db", dbInfo.Id);
        Assert.AreEqual("nonexistent_db", dbInfo.Name);
        Assert.IsEmpty(dbInfo.Tables);
    }

    [TestMethod]
    public async Task TestGetSampleDataBatch_WithErrors()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);

        var tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Users"] = new List<string> { "id", "nonexistent_column" },
            ["NonExistentTable"] = new List<string> { "some_column" }
        };

        var sampleDataBatch = await connector.GetSampleDataBatchAsync("testdb", tableColumns, 3);

        Assert.IsNotNull(sampleDataBatch);

        // Should have entries for both tables
        Assert.IsTrue(sampleDataBatch.ContainsKey("Users"));
        Assert.IsTrue(sampleDataBatch.ContainsKey("NonExistentTable"));

        var usersData = sampleDataBatch["Users"];
        Assert.IsTrue(usersData.ContainsKey("id"));
        Assert.IsNotEmpty(usersData["id"]);

        // Nonexistent column should have empty array (error handled gracefully)
        Assert.IsTrue(usersData.ContainsKey("nonexistent_column"));
        Assert.IsEmpty(usersData["nonexistent_column"]);
    }

    [TestMethod]
    public async Task TestGetColumnsForAllTablesAsync_EmptyTableList()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var emptyTableList = Array.Empty<string>();

        var columnsByTable = await connector.GetColumnsForAllTablesAsync("testdb", emptyTableList);

        Assert.IsNotNull(columnsByTable);
        Assert.IsEmpty(columnsByTable);
    }

    [TestMethod]
    public async Task TestGetSampleDataBatchAsync_EmptyTableColumns()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        var emptyTableColumns = new Dictionary<string, IReadOnlyList<string>>();

        var sampleDataBatch = await connector.GetSampleDataBatchAsync("testdb", emptyTableColumns, 3);

        Assert.IsNotNull(sampleDataBatch);
        Assert.HasCount(0, sampleDataBatch);
    }

    [TestMethod]
    public async Task TestIsBinaryType_CaseInsensitive()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);

        // Test case variations
        Assert.IsTrue(connector.IsBinaryType("BLOB"));
        Assert.IsTrue(connector.IsBinaryType("blob"));
        Assert.IsTrue(connector.IsBinaryType("Blob"));
        Assert.IsTrue(connector.IsBinaryType("VARBINARY(100)"));
        Assert.IsTrue(connector.IsBinaryType("varbinary(100)"));
    }

    [TestMethod]
    public async Task TestIsTextType_CaseInsensitive()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);

        // Test case variations
        Assert.IsTrue(connector.IsTextType("TEXT"));
        Assert.IsTrue(connector.IsTextType("text"));
        Assert.IsTrue(connector.IsTextType("Text"));
        Assert.IsTrue(connector.IsTextType("LONGTEXT"));
        Assert.IsTrue(connector.IsTextType("longtext"));
    }

    [TestMethod]
    public async Task TestFilterColumnsForSampleData_AllColumnsFiltered()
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

        // Create a list with only binary and text columns
        var columns = new List<ColumnInfo>
        {
            new ColumnInfo
            {
                Name = "blob_col",
                Type = "BLOB",
                IsPrimaryKey = false
            },
            new ColumnInfo
            {
                Name = "text_col",
                Type = "TEXT",
                IsPrimaryKey = false
            }
        };

        var filteredColumns = connector.FilterColumnsForSampleData(columns);

        // All columns should be filtered out
        Assert.IsEmpty(filteredColumns);
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo_LimitRespected()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = new SampleDataConfig
            {
                Limit = 2, // Only get 2 examples
                ExcludeBinaryData = false,
                ExcludeTextData = false
            }
        };

        var connector = new MockConnector(config);
        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);

        var idColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "id");
        Assert.IsNotNull(idColumn);
        Assert.IsNotNull(idColumn.Examples);

        // Should only have 2 examples (respecting the limit)
        Assert.HasCount(2, idColumn.Examples);
    }

    [TestMethod]
    public async Task TestGetDatabaseInfo_DefaultLimit()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            SampleData = null // No config, should use default limit of 3
        };

        var connector = new MockConnector(config);
        var dbInfo = await connector.GetDatabaseInfoAsync("testdb");

        var usersTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "Users");
        Assert.IsNotNull(usersTable);

        var idColumn = usersTable.Columns.FirstOrDefault(c => c.Name == "id");
        Assert.IsNotNull(idColumn);
        Assert.IsNotNull(idColumn.Examples);

        // Should have default 3 examples
        Assert.HasCount(3, idColumn.Examples);
    }

    [TestMethod]
    public async Task TestCancellationToken_PropagatedThroughMethods()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql
        };

        var connector = new MockConnector(config);
        using var cts = new CancellationTokenSource();

        // Test that cancellation token is accepted (doesn't throw)
        await connector.ConnectAsync(cts.Token);
        await connector.GetDatabasesAsync(cts.Token);
        await connector.GetTablesAsync("testdb", cts.Token);
        await connector.GetColumnsAsync("testdb", "Users", cts.Token);
        await connector.GetSampleDataAsync("testdb", "Users", "id", 3, cts.Token);
        await connector.DisconnectAsync(cts.Token);

#pragma warning disable MSTEST0032 // La condition d’assertion est toujours vraie
        // If we got here, cancellation tokens were accepted
        Assert.IsTrue(true);
#pragma warning restore MSTEST0032 // La condition d’assertion est toujours vraie
    }
}
