using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Models;

[TestClass]
public sealed class DatabaseTest
{
    private static DatabaseInfo CreateSampleDatabaseInfo()
    {
        return new DatabaseInfo
        {
            Id = "db_001",
            Name = "SampleDatabase",
            Schema = "public",
            Tables =
            [
                new TableInfo
                {
                    Name = "Users",
                    Description = "User information",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "id",
                            Type = "INTEGER",
                            IsPrimaryKey = true,
                            Description = "User ID",
                            Examples = ["1", "2", "3"]
                        },
                        new ColumnInfo
                        {
                            Name = "username",
                            Type = "TEXT",
                            IsPrimaryKey = false,
                            Description = "Username",
                            Examples = ["john_doe", "jane_smith"]
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Products",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "id",
                            Type = "INTEGER",
                            IsPrimaryKey = true
                        },
                        new ColumnInfo
                        {
                            Name = "name",
                            Type = "TEXT",
                            IsPrimaryKey = false
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };
    }

    [TestMethod]
    public void TestDatabaseConstruction()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        Assert.AreEqual("db_001", database.Id);
        Assert.AreEqual("SampleDatabase", database.Name);
        Assert.AreEqual("public", database.Schema);
    }

    [TestMethod]
    public void TestGetTableNames()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        var tableNames = database.GetTableNames();

        Assert.HasCount(2, tableNames);
        Assert.IsTrue(tableNames.Contains("Users"));
        Assert.IsTrue(tableNames.Contains("Products"));
    }

    [TestMethod]
    public void TestGetTable()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        var usersTable = database.GetTable("Users");
        Assert.IsNotNull(usersTable);
        Assert.AreEqual("Users", usersTable.Name);
        Assert.HasCount(2, usersTable.Columns);

        var productsTable = database.GetTable("Products");
        Assert.IsNotNull(productsTable);
        Assert.AreEqual("Products", productsTable.Name);

        var nonExistent = database.GetTable("NonExistent");
        Assert.IsNull(nonExistent);
    }

    [TestMethod]
    public void TestGetAllTables()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        var allTables = database.Tables;

        Assert.HasCount(2, allTables);
        Assert.IsTrue(allTables.Any(t => t.Name == "Users"));
        Assert.IsTrue(allTables.Any(t => t.Name == "Products"));
    }

    [TestMethod]
    public void TestToString()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        var result = database.ToString();

        Assert.Contains("[DB_ID] SampleDatabase", result);
        Assert.Contains("[Schema]", result);
        Assert.Contains("# Table: Users", result);
        Assert.Contains("# Table: Products", result);
        Assert.Contains("id: INTEGER, Primary Key, User ID, Examples: [1, 2, 3]", result);
    }

    [TestMethod]
    public void TestToJSON()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        var result = database.ToJson();

        Assert.AreSame(dbInfo, result);
        Assert.AreEqual("db_001", result.Id);
        Assert.AreEqual("SampleDatabase", result.Name);
        Assert.HasCount(2, result.Tables);
    }

    [TestMethod]
    public void TestDatabaseWithNoSchema()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "db_002",
            Name = "TestDB",
            Schema = null,
            Tables = []
        };

        var database = new Database(dbInfo);

        Assert.AreEqual("db_002", database.Id);
        Assert.AreEqual("TestDB", database.Name);
        Assert.IsNull(database.Schema);
        Assert.HasCount(0, database.GetTableNames());
        Assert.HasCount(0, database.Tables);
    }

    [TestMethod]
    public void TestConstructor_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => {
            _ = new Database(null!);
        });
    }

    [TestMethod]
    public void TestTableInitialization()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var database = new Database(dbInfo);

        // Verify that tables are properly initialized
        var usersTable = database.GetTable("Users");
        Assert.IsNotNull(usersTable);

        var idColumn = usersTable.GetColumn("id");
        Assert.IsNotNull(idColumn);
        Assert.AreEqual("INTEGER", idColumn.Type);
        Assert.IsTrue(idColumn.IsPrimaryKey);
    }
}
