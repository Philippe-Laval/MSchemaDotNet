using MSchemaDotNet.Types;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// Factory for creating database connectors based on configuration.
/// </summary>
public static class ConnectorFactory
{
    /// <summary>
    /// Creates a database connector instance based on the database type specified in the configuration.
    /// </summary>
    /// <param name="config">Database configuration</param>
    /// <returns>A connector instance for the specified database type</returns>
    /// <exception cref="ArgumentNullException">Thrown when config is null</exception>
    /// <exception cref="NotSupportedException">Thrown when the database type is not supported</exception>
    public static BaseConnector CreateConnector(DatabaseConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return config.Type switch
        {
            DatabaseType.Sqlite => new SqliteConnector(config),
            DatabaseType.MySql => new MySQLConnector(config),
            DatabaseType.PostgreSql => new PostgreSQLConnector(config),
            DatabaseType.OceanBaseOracle => new OceanBaseOracleConnector(config),
            DatabaseType.Oracle => new OracleConnector(config),
            DatabaseType.SqlServer => new SqlServerConnector(config),

            _ => throw new NotSupportedException(
                $"Unsupported database type: {config.Type}")
        };
    }
}
