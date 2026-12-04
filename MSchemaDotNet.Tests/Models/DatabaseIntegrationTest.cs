using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Models;

[TestClass]
public sealed class DatabaseIntegrationTest
{
    [TestMethod]
    public void TestDatabaseToStringFormat()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "asset_db",
            Name = "AssetManagement",
            Schema = "public",
            Tables =
            [
                new TableInfo
                {
                    Name = "Assets",
                    Description = "Asset tracking table",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "asset_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Description = "Unique asset identifier",
                            Examples = ["1001", "1002", "1003"]
                        },
                        new ColumnInfo
                        {
                            Name = "asset_name",
                            Type = "VARCHAR(255)",
                            IsPrimaryKey = false,
                            Description = "Name of the asset",
                            Nullable = false,
                            Examples = ["Laptop", "Monitor", "Keyboard"]
                        },
                        new ColumnInfo
                        {
                            Name = "purchase_date",
                            Type = "DATE",
                            IsPrimaryKey = false,
                            Nullable = true
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);
        var output = database.ToString();

        Console.WriteLine(output);

        // Verify format
        Assert.StartsWith("[DB_ID] AssetManagement", output);
        Assert.Contains("[Schema]", output);
        Assert.Contains("# Table: Assets", output);
        Assert.Contains("asset_id: BIGINT, Primary Key, Unique asset identifier, Examples: [1001, 1002, 1003]", output);
        Assert.Contains("asset_name: VARCHAR(255), Name of the asset, Examples: [Laptop, Monitor, Keyboard]", output);
        Assert.Contains("purchase_date: DATE", output);
    }

    [TestMethod]
    public void TestJsonSerializationRoundTrip()
    {
        var originalDbInfo = new DatabaseInfo
        {
            Id = "test_db",
            Name = "TestDatabase",
            Schema = "dbo",
            Tables =
            [
                new TableInfo
                {
                    Name = "Categories",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "id",
                            Type = "INT",
                            IsPrimaryKey = true
                        },
                        new ColumnInfo
                        {
                            Name = "name",
                            Type = "NVARCHAR(100)",
                            IsPrimaryKey = false
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(originalDbInfo);

        // Serialize to JSON
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(database.ToJson(), options);
        Console.WriteLine("Serialized JSON:");
        Console.WriteLine(json);

        Assert.IsNotNull(json);
        Assert.Contains("\"id\": \"test_db\"", json);
        Assert.Contains("\"name\": \"TestDatabase\"", json);

        // Deserialize back
        var deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
        Assert.IsNotNull(deserializedDbInfo);
        Assert.AreEqual("test_db", deserializedDbInfo.Id);
        Assert.AreEqual("TestDatabase", deserializedDbInfo.Name);
        Assert.AreEqual("dbo", deserializedDbInfo.Schema);
        Assert.HasCount(1, deserializedDbInfo.Tables);

        // Create new DatabaseName from deserialized data
        var newDatabase = new Database(deserializedDbInfo);
        Assert.AreEqual("test_db", newDatabase.Id);
        Assert.HasCount(1, newDatabase.GetTableNames());
    }

    [TestMethod]
    public void TestComplexDatabaseWithMultipleTables()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "ecommerce_db",
            Name = "ECommerceSystem",
            Tables =
            [
                new TableInfo
                {
                    Name = "Customers",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "customer_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Examples = ["1", "2", "3"]
                        },
                        new ColumnInfo
                        {
                            Name = "email",
                            Type = "VARCHAR(255)",
                            IsPrimaryKey = false,
                            Examples = ["user@example.com"]
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Orders",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "order_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true
                        },
                        new ColumnInfo
                        {
                            Name = "customer_id",
                            Type = "BIGINT",
                            IsPrimaryKey = false,
                            Description = "Foreign key to Customers"
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "OrderItems",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "item_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true
                        },
                        new ColumnInfo
                        {
                            Name = "order_id",
                            Type = "BIGINT",
                            IsPrimaryKey = false
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);

        Assert.AreEqual("ecommerce_db", database.Id);
        Assert.AreEqual("ECommerceSystem", database.Name);
        Assert.HasCount(3, database.GetTableNames());

        var customersTable = database.GetTable("Customers");
        Assert.IsNotNull(customersTable);
        Assert.HasCount(2, customersTable.Columns);

        var ordersTable = database.GetTable("Orders");
        Assert.IsNotNull(ordersTable);

        var orderItemsTable = database.GetTable("OrderItems");
        Assert.IsNotNull(orderItemsTable);

        var output = database.ToString();
        Assert.Contains("# Table: Customers", output);
        Assert.Contains("# Table: Orders", output);
        Assert.Contains("# Table: OrderItems", output);
    }
}
