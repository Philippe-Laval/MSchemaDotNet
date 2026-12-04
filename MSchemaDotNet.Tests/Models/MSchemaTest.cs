using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet.Tests.Models;

[TestClass]
public sealed class MSchemaTest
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
                            Description = "Product ID",
                            IsPrimaryKey = true,
                            Examples = ["1", "2", "3"]
                        },
                        new ColumnInfo
                        {
                            Name = "name",
                            Type = "TEXT",
                            IsPrimaryKey = false,
                            Description = "Product name",
                            Examples = ["Product A", "Product B", "Product C"]
                        },
                        new ColumnInfo
                        {
                            Name = "price",
                            Type = "FLOAT",
                            IsPrimaryKey = false,
                            Description = "Product price",
                            Examples = ["1.0", "2.0", "3.0"]
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Cities",
                    Description = "City information",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "id",
                            Type = "INTEGER",
                            IsPrimaryKey = true,
                            Description = "City ID",
                            Examples = ["1", "2", "3"]
                        },
                        new ColumnInfo
                        {
                            Name = "name",
                            Type = "TEXT",
                            IsPrimaryKey = false,
                            Description = "City name",
                            Examples = ["New York", "Los Angeles", "Chicago"]
                        }
                    ],
                    ForeignKeys = []
                },
            ]
        };
    }

    [TestMethod]
    public void TestDatabaseConstructionWithAllTablesAndColumns()
    {
        var dbInfo = CreateSampleDatabaseInfo();
        var mSchema = new MSchema(dbInfo);
        var mschemaStr = mSchema.ToString();

        Assert.IsNotNull(mschemaStr);
        Assert.IsNotEmpty(mschemaStr);
        Assert.Contains("# Table: Users", mschemaStr);
        Assert.Contains("# Table: Products", mschemaStr);
        Assert.Contains("(price: FLOAT, Product price, Examples: [1.0, 2.0, 3.0])", mschemaStr);
        Assert.Contains("# Table: Cities", mschemaStr);
        Assert.Contains("(name: TEXT, City name, Examples: [New York, Los Angeles, Chicago])", mschemaStr);
    }

    [TestMethod]
    public void TestDatabaseConstructionWithSomeTablesAndSomeColumns()
    {
        IReadOnlyDictionary<string, IReadOnlyList<string>> _tableColumns = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Users"] = new List<string>() { "id", "username" },
            // not "price" column for "Products" table
            ["Products"] = new List<string> { "id", "name" }
            // table "Cities" not included
        };

        var dbInfo = CreateSampleDatabaseInfo();
        var mSchema = new MSchema(dbInfo, _tableColumns);
        var mschemaStr = mSchema.ToString();

        Assert.IsNotNull(mschemaStr);
        Assert.IsNotEmpty(mschemaStr);
        Assert.Contains("# Table: Users", mschemaStr);
        Assert.Contains("# Table: Products", mschemaStr);
        Assert.DoesNotContain("(price: FLOAT, Product price, Examples: [1.0, 2.0, 3.0])", mschemaStr);
        Assert.DoesNotContain("# Table: Cities", mschemaStr);
    }
}
