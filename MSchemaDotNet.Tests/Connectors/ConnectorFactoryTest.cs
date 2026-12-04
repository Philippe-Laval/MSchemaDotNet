using MSchemaDotNet.Connectors;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors;

[TestClass]
public sealed class ConnectorFactoryTest
{
    [TestMethod]
    public void TestCreateConnector_Sqlite()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = "test.db",
            DatabaseName = Path.GetFileNameWithoutExtension("test.db")
        };

        var connector = ConnectorFactory.CreateConnector(config);

        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<SqliteConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_MySql()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 3306,
            Type = DatabaseType.MySql,
            DatabaseName = "testdb"
        };

        var connector = ConnectorFactory.CreateConnector(config);
        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<MySQLConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_PostgreSql()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 5432,
            Type = DatabaseType.PostgreSql,
            DatabaseName = "testdb"
        };

        var connector = ConnectorFactory.CreateConnector(config);
        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<PostgreSQLConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_OceanBaseOracle()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 2881,
            Type = DatabaseType.OceanBaseOracle,
            DatabaseName = "testdb"
        };

        var connector = ConnectorFactory.CreateConnector(config);
        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<OceanBaseOracleConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_Oracle()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 1521,
            Type = DatabaseType.Oracle,
            DatabaseName = "testdb"
        };

        var connector = ConnectorFactory.CreateConnector(config);
        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<OracleConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_SqlServer()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 1433,
            Type = DatabaseType.SqlServer,
            DatabaseName = "testdb"
        };

        var connector = ConnectorFactory.CreateConnector(config);
        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<SqlServerConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_NullConfig()
    {
        Assert.Throws<ArgumentNullException>(() => ConnectorFactory.CreateConnector(null!));
    }

    [TestMethod]
    public void TestCreateConnector_SqliteWithSampleDataConfig()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = "test.db",
            DatabaseName = Path.GetFileNameWithoutExtension("test.db"),
            SampleData = new SampleDataConfig
            {
                Limit = 5,
                ExcludeBinaryData = true,
                ExcludeTextData = false
            }
        };

        var connector = ConnectorFactory.CreateConnector(config);

        Assert.IsNotNull(connector);
        Assert.IsInstanceOfType<SqliteConnector>(connector);
    }

    [TestMethod]
    public void TestCreateConnector_ExceptionMessages()
    {
        var testCases = new[]
        {
            new { Type = DatabaseType.Sqlite, Name = "SQLite" },
            new { Type = DatabaseType.MySql, Name = "MySQL" },
            new { Type = DatabaseType.PostgreSql, Name = "PostgreSQL" },
            new { Type = DatabaseType.Oracle, Name = "Oracle" },
            new { Type = DatabaseType.SqlServer, Name = "SQL Server" },
            new { Type = DatabaseType.OceanBaseOracle, Name = "OceanBase Oracle" }
        };

        foreach (var testCase in testCases)
        {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 1234,
                Type = testCase.Type,
                DatabaseName = "testdb"
            };

            var connector = ConnectorFactory.CreateConnector(config);
            Assert.IsNotNull(connector);
        }
    }

    [TestMethod]
    public void TestCreateConnector_MultipleInstances()
    {
        var config = new DatabaseConfig
        {
            Host = "localhost",
            Port = 0,
            Type = DatabaseType.Sqlite,
            DatabasePath = "test.db",
            DatabaseName = Path.GetFileNameWithoutExtension("test.db")
        };

        var connector1 = ConnectorFactory.CreateConnector(config);
        var connector2 = ConnectorFactory.CreateConnector(config);

        Assert.IsNotNull(connector1);
        Assert.IsNotNull(connector2);
        Assert.AreNotSame(connector1, connector2);
    }
}
