using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Models;

/// <summary>
/// Visual demonstration tests that output formatted results to console.
/// These tests verify the formatting and provide visual examples.
/// </summary>
[TestClass]
public sealed class VisualDemonstrationTest
{
    [TestMethod]
    public void DemonstrateTableFormatting()
    {
        var tableInfo = new TableInfo
        {
            Name = "Employees",
            Description = "Employee information table",
            Columns =
            [
                new ColumnInfo
                {
                    Name = "employee_id",
                    Type = "BIGINT",
                    IsPrimaryKey = true,
                    Description = "Unique employee identifier",
                    Nullable = false,
                    Examples = ["1001", "1002", "1003"]
                },
                new ColumnInfo
                {
                    Name = "first_name",
                    Type = "VARCHAR(100)",
                    IsPrimaryKey = false,
                    Description = "Employee first name",
                    Nullable = false,
                    Examples = ["John", "Jane", "Bob"]
                },
                new ColumnInfo
                {
                    Name = "last_name",
                    Type = "VARCHAR(100)",
                    IsPrimaryKey = false,
                    Description = "Employee last name",
                    Nullable = false,
                    Examples = ["Doe", "Smith", "Johnson"]
                },
                new ColumnInfo
                {
                    Name = "email",
                    Type = "VARCHAR(255)",
                    IsPrimaryKey = false,
                    Description = "Employee email address",
                    Nullable = true,
                    Examples = ["john.doe@company.com", "jane.smith@company.com"]
                },
                new ColumnInfo
                {
                    Name = "department_id",
                    Type = "BIGINT",
                    IsPrimaryKey = false,
                    Description = "Foreign key to Departments table",
                    Nullable = true
                },
                new ColumnInfo
                {
                    Name = "hire_date",
                    Type = "DATE",
                    IsPrimaryKey = false,
                    Description = "Date when employee was hired",
                    Nullable = false,
                    Examples = ["2020-01-15", "2021-06-20", "2022-03-10"]
                },
                new ColumnInfo
                {
                    Name = "salary",
                    Type = "DECIMAL(10,2)",
                    IsPrimaryKey = false,
                    Description = "Employee annual salary",
                    Nullable = true,
                    Examples = ["50000.00", "75000.00", "100000.00"]
                }
            ],
            ForeignKeys = []
        };

        var table = new Table(tableInfo);
        var output = table.ToString();

        Console.WriteLine("=== Table Formatting Demonstration ===");
        Console.WriteLine(output);
        Console.WriteLine();

        Assert.Contains("# Table: Employees", output);
        Assert.Contains("employee_id: BIGINT, Primary Key", output);
    }

    [TestMethod]
    public void DemonstrateDatabaseFormatting()
    {
        var dbInfo = new DatabaseInfo
        {
            Id = "hr_system_v2",
            Name = "HumanResourcesSystem",
            Schema = "hr_schema",
            Tables =
            [
                new TableInfo
                {
                    Name = "Departments",
                    Description = "Department information",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "dept_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Description = "Department ID",
                            Examples = ["100", "200", "300"]
                        },
                        new ColumnInfo
                        {
                            Name = "dept_name",
                            Type = "VARCHAR(100)",
                            IsPrimaryKey = false,
                            Description = "Department name",
                            Examples = ["Engineering", "Sales", "HR"]
                        },
                        new ColumnInfo
                        {
                            Name = "manager_id",
                            Type = "BIGINT",
                            IsPrimaryKey = false,
                            Description = "Employee ID of department manager",
                            Nullable = true
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Employees",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "emp_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true,
                            Examples = ["1001", "1002"]
                        },
                        new ColumnInfo
                        {
                            Name = "full_name",
                            Type = "VARCHAR(200)",
                            IsPrimaryKey = false,
                            Examples = ["John Doe", "Jane Smith"]
                        },
                        new ColumnInfo
                        {
                            Name = "dept_id",
                            Type = "BIGINT",
                            IsPrimaryKey = false,
                            Description = "Foreign key to Departments"
                        }
                    ],
                    ForeignKeys = []
                },
                new TableInfo
                {
                    Name = "Salaries",
                    Columns =
                    [
                        new ColumnInfo
                        {
                            Name = "salary_id",
                            Type = "BIGINT",
                            IsPrimaryKey = true
                        },
                        new ColumnInfo
                        {
                            Name = "emp_id",
                            Type = "BIGINT",
                            IsPrimaryKey = false,
                            Description = "Foreign key to Employees"
                        },
                        new ColumnInfo
                        {
                            Name = "amount",
                            Type = "DECIMAL(12,2)",
                            IsPrimaryKey = false,
                            Examples = ["65000.00", "85000.00"]
                        },
                        new ColumnInfo
                        {
                            Name = "effective_date",
                            Type = "DATE",
                            IsPrimaryKey = false,
                            Examples = ["2023-01-01", "2024-01-01"]
                        }
                    ],
                    ForeignKeys = []
                }
            ]
        };

        var database = new Database(dbInfo);
        var output = database.ToString();

        Console.WriteLine("=== DatabaseName Formatting Demonstration ===");
        Console.WriteLine(output);
        Console.WriteLine();
        Console.WriteLine($"=== DatabaseName Info ===");
        Console.WriteLine($"ID: {database.Id}");
        Console.WriteLine($"Name: {database.Name}");
        Console.WriteLine($"Schema: {database.Schema}");
        Console.WriteLine($"Total Tables: {database.GetTableNames().Count}");
        Console.WriteLine();

        foreach (var tableName in database.GetTableNames())
        {
            var table = database.GetTable(tableName);
            if (table != null)
            {
                Console.WriteLine($"Table '{tableName}' has {table.Columns.Count} columns");
            }
        }

        Assert.Contains("[DB_ID] HumanResourcesSystem", output);
        Assert.Contains("[Schema]", output);
        Assert.Contains("# Table: Departments", output);
        Assert.Contains("# Table: Employees", output);
        Assert.Contains("# Table: Salaries", output);
    }

    [TestMethod]
    public void DemonstrateMinimalTable()
    {
        var tableInfo = new TableInfo
        {
            Name = "SimpleLog",
            Columns =
            [
                new ColumnInfo
                {
                    Name = "id",
                    Type = "BIGINT",
                    IsPrimaryKey = true
                },
                new ColumnInfo
                {
                    Name = "message",
                    Type = "TEXT",
                    IsPrimaryKey = false
                },
                new ColumnInfo
                {
                    Name = "timestamp",
                    Type = "TIMESTAMP",
                    IsPrimaryKey = false
                }
            ],
            ForeignKeys = []
        };

        var table = new Table(tableInfo);
        var output = table.ToString();

        Console.WriteLine("=== Minimal Table (No Descriptions/Examples) ===");
        Console.WriteLine(output);
        Console.WriteLine();

        Assert.Contains("# Table: SimpleLog", output);
        Assert.Contains("(id: BIGINT, Primary Key)", output);
        Assert.Contains("(message: TEXT)", output);
        Assert.Contains("(timestamp: TIMESTAMP)", output);
    }
}
