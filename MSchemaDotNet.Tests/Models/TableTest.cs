using Microsoft.VisualStudio.TestTools.UnitTesting;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System.Runtime.InteropServices;

namespace MSchemaDotNet.Tests.Models;

[TestClass]
public sealed class TableTest
{
    [TestMethod]
    public void TestTableConstruction()
    {
        var tableInfo = new TableInfo
        {
            Name = "Users",
            Description = "User information table",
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
                    Nullable = false,
                    Examples = ["john_doe", "jane_smith"]
                },
                new ColumnInfo
                {
                    Name = "email",
                    Type = "TEXT",
                    IsPrimaryKey = false,
                    Examples = ["john@example.com", "jane@example.com"]
                }
            ],
            ForeignKeys = []
        };

        var table = new Table(tableInfo);

        Assert.AreEqual("Users", table.Name);
        Assert.HasCount(3, table.Columns);
    }

    [TestMethod]
    public void TestGetColumn()
    {
        var tableInfo = new TableInfo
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
        };

        var table = new Table(tableInfo);

        var idColumn = table.GetColumn("id");
        Assert.IsNotNull(idColumn);
        Assert.AreEqual("id", idColumn.Name);
        Assert.IsTrue(idColumn.IsPrimaryKey);

        var nameColumn = table.GetColumn("name");
        Assert.IsNotNull(nameColumn);
        Assert.AreEqual("name", nameColumn.Name);
        Assert.IsFalse(nameColumn.IsPrimaryKey);

        var nonExistent = table.GetColumn("nonexistent");
        Assert.IsNull(nonExistent);
    }

    [TestMethod]
    public void TestToString_WithAllAttributes()
    {
        var tableInfo = new TableInfo
        {
            Name = "Users",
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
        };

        var table = new Table(tableInfo);
        var result = table.ToString();

        Assert.Contains("# Table: Users", result);
        Assert.Contains("(id: INTEGER, Primary Key, User ID, Examples: [1, 2, 3])", result);
        Assert.Contains("(username: TEXT, Username, Examples: [john_doe, jane_smith])", result);
    }

    [TestMethod]
    public void TestToString_MinimalColumn()
    {
        var tableInfo = new TableInfo
        {
            Name = "SimpleTable",
            Columns =
            [
                new ColumnInfo
                {
                    Name = "col1",
                    Type = "TEXT",
                    IsPrimaryKey = false
                }
            ],
            ForeignKeys = []
        };

        var table = new Table(tableInfo);
        var result = table.ToString();

        Assert.Contains("# Table: SimpleTable", result);
        Assert.Contains("(col1: TEXT)", result);
    }

    [TestMethod]
    public void TestToJSON()
    {
        var tableInfo = new TableInfo
        {
            Name = "Products",
            Columns =
            [
                new ColumnInfo
                {
                    Name = "id",
                    Type = "INTEGER",
                    IsPrimaryKey = true
                }
            ],
            ForeignKeys = []
        };

        var table = new Table(tableInfo);
        var result = table.ToJSON();

        Assert.AreSame(tableInfo, result);
        Assert.AreEqual("Products", result.Name);
        Assert.HasCount(1, result.Columns);
    }

    [TestMethod]
    public void TestConstructor_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => { 
            _ = new Table(null!); 
        });        
    }
}
