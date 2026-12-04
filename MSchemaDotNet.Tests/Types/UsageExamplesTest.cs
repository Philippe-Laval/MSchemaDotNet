using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Types;

/// <summary>
/// Practical usage examples demonstrating common scenarios.
/// </summary>
[TestClass]
public sealed class UsageExamplesTest
{
    [TestMethod]
    public void Example_CreateAndQueryDatabase()
    {
        // Create a database schema
        var dbInfo = new DatabaseInfo
        {
            Id = "blog_db",
            Name = "BlogDatabase",
            Schema = "public",
            Tables =
            [
                new TableInfo
                {
                    Name = "Posts",
                    Columns =
                    [
                        new ColumnInfo { Name = "id", Type = "BIGINT", IsPrimaryKey = true },
                        new ColumnInfo { Name = "title", Type = "VARCHAR(200)", IsPrimaryKey = false },
                        new ColumnInfo { Name = "content", Type = "TEXT", IsPrimaryKey = false },
                        new ColumnInfo { Name = "author_id", Type = "BIGINT", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Authors",
                    Columns =
                    [
                        new ColumnInfo { Name = "id", Type = "BIGINT", IsPrimaryKey = true },
                        new ColumnInfo { Name = "name", Type = "VARCHAR(100)", IsPrimaryKey = false },
                        new ColumnInfo { Name = "email", Type = "VARCHAR(255)", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);

        // Query the database
        Assert.AreEqual("blog_db", database.Id);
        Assert.HasCount(2, database.GetTableNames());

        // Get a specific table
        var postsTable = database.GetTable("Posts");
        Assert.IsNotNull(postsTable);
        Assert.HasCount(4, postsTable.Columns);

        // Get a specific column
        var titleColumn = postsTable.GetColumn("title");
        Assert.IsNotNull(titleColumn);
        Assert.AreEqual("VARCHAR(200)", titleColumn.Type);
        Assert.IsFalse(titleColumn.IsPrimaryKey);
    }

    [TestMethod]
    public void Example_FindPrimaryKeys()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "test_db",
            Name = "TestDB",
            Tables =
            [
                new TableInfo
                {
                    Name = "Users",
                    Columns =
                    [
                        new ColumnInfo { Name = "id", Type = "BIGINT", IsPrimaryKey = true },
                        new ColumnInfo { Name = "username", Type = "VARCHAR(50)", IsPrimaryKey = false },
                        new ColumnInfo { Name = "created_at", Type = "TIMESTAMP", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);
        var usersTable = database.GetTable("Users");

        // Find all primary key columns
        var primaryKeys = usersTable!.Columns
            .Where(col => col.IsPrimaryKey)
            .Select(col => col.Name)
            .ToList();

        Assert.HasCount(1, primaryKeys);
        Assert.AreEqual("id", primaryKeys[0]);
    }

    [TestMethod]
    public void Example_FilterTablesByColumnType()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "analytics_db",
            Name = "AnalyticsDB",
            Tables =
            [
                new TableInfo
                {
                    Name = "Events",
                    Columns =
                    [
                        new ColumnInfo { Name = "event_id", Type = "BIGINT", IsPrimaryKey = true },
                        new ColumnInfo { Name = "event_time", Type = "TIMESTAMP", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Users",
                    Columns =
                    [
                        new ColumnInfo { Name = "user_id", Type = "BIGINT", IsPrimaryKey = true },
                        new ColumnInfo { Name = "name", Type = "VARCHAR(100)", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Sessions",
                    Columns =
                    [
                        new ColumnInfo { Name = "session_id", Type = "UUID", IsPrimaryKey = true },
                        new ColumnInfo { Name = "start_time", Type = "TIMESTAMP", IsPrimaryKey = false }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);

        // Find all tables that have a TIMESTAMP column
        var tablesWithTimestamp = database.Tables
            .Where(table => table.Columns.Any(col => col.Type == "TIMESTAMP"))
            .Select(table => table.Name)
            .ToList();

        Assert.HasCount(2, tablesWithTimestamp);
        Assert.Contains("Events", tablesWithTimestamp);
        Assert.Contains("Sessions", tablesWithTimestamp);
    }

    [TestMethod]
    public void Example_JsonWorkflow()
    {
        // Create database schema
        var dbInfo = new DatabaseInfo
        {
            Id = "inventory_db",
            Name = "InventorySystem",
            Tables =
            [
                new TableInfo
                {
                    Name = "Products",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "product_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Examples = ["1", "2", "3"]
                        },
                        new ColumnInfo
                        {
                            Name = "name",
                            Type = "VARCHAR(200)",
                            IsPrimaryKey = false,
                            Examples = ["Widget A", "Widget B"]
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);

        // Serialize to JSON
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(database.ToJson(), options);

        // Deserialize and recreate
        var deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
        Assert.IsNotNull(deserializedDbInfo);

        var recreatedDatabase = new Database(deserializedDbInfo);

        // Verify it's the same
        Assert.AreEqual(database.Id, recreatedDatabase.Id);
        Assert.AreEqual(database.Name, recreatedDatabase.Name);
        Assert.HasCount(database.GetTableNames().Count, recreatedDatabase.GetTableNames());

        var originalTable = database.GetTable("Products");
        var recreatedTable = recreatedDatabase.GetTable("Products");

        Assert.IsNotNull(originalTable);
        Assert.IsNotNull(recreatedTable);
        Assert.HasCount(originalTable.Columns.Count, recreatedTable.Columns);
    }

    [TestMethod]
    public void Example_ColumnAnalysis()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "analysis_db",
            Name = "DataAnalysis",
            Tables =
            [
                new TableInfo
                {
                    Name = "Measurements",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Nullable = false
                        },
                        new ColumnInfo
                        {
                            Name = "value",
                            Type = "DECIMAL(10,2)",
                            IsPrimaryKey = false,
                            Nullable = false,
                            Examples = ["123.45", "678.90"]
                        },
                        new ColumnInfo
                        {
                            Name = "notes",
                            Type = "TEXT",
                            IsPrimaryKey = false,
                            Nullable = true,
                            Description = "Optional notes"
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);
        var table = database.GetTable("Measurements")!;

        // Count nullable vs non-nullable columns
        var nullableCount = table.Columns.Count(col => col.Nullable == true);
        var nonNullableCount = table.Columns.Count(col => col.Nullable == false);

        Assert.AreEqual(1, nullableCount);
        Assert.AreEqual(2, nonNullableCount);

        // Find columns with examples
        var columnsWithExamples = table.Columns
            .Where(col => col.Examples is { Count: > 0 })
            .Select(col => col.Name)
            .ToList();

        Assert.HasCount(1, columnsWithExamples);
        Assert.AreEqual("value", columnsWithExamples[0]);

        // Find columns with descriptions
        var columnsWithDescriptions = table.Columns
            .Where(col => !string.IsNullOrWhiteSpace(col.Description))
            .Select(col => new { col.Name, col.Description })
            .ToList();

        Assert.HasCount(1, columnsWithDescriptions);
        Assert.AreEqual("notes", columnsWithDescriptions[0].Name);
    }
}
