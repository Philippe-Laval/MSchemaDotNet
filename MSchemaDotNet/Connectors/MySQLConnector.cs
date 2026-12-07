using MSchemaDotNet.Types;
using MySqlConnector;
using System.Data;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// MySQL database connector implementation.
/// </summary>
public class MySQLConnector : BaseConnector
{
    private MySqlConnection? _connection;

    public MySQLConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        var connectionString = new MySqlConnectionStringBuilder
        {
            Server = _config.Host,
            Port = (uint) (_config.Port ?? 3306),
            UserID = _config.User ?? "root",
            Password = _config.Password ?? string.Empty,
            AllowUserVariables = true
        }.ConnectionString;

        _connection = new MySqlConnection(connectionString);
        await _connection.OpenAsync(cancellationToken);
    }

    public override async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_connection != null)
        {
            await _connection.CloseAsync();
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public override async Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var databases = new List<string>();
        await using var command = new MySqlCommand("SHOW DATABASES", _connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            databases.Add(reader.GetString(0));
        }

        return databases;
    }

    public override async Task<IReadOnlyList<string>> GetTablesAsync(string database, CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var tables = new List<string>();
        await using var command = new MySqlCommand($"SHOW TABLES FROM `{database}`", _connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    public override async Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string database,
        string table,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var columns = new List<ColumnInfo>();
        var query = @"
            SELECT 
                COLUMN_NAME,
                DATA_TYPE,
                COLUMN_TYPE,
                IS_NULLABLE,
                COLUMN_KEY,
                COLUMN_DEFAULT,
                COLUMN_COMMENT
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @database AND TABLE_NAME = @table
            ORDER BY ORDINAL_POSITION";

        await using var command = new MySqlCommand(query, _connection);
        command.Parameters.AddWithValue("@database", database);
        command.Parameters.AddWithValue("@table", table);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(new ColumnInfo
            {
                Name = reader.GetString("COLUMN_NAME"),
                Type = reader.GetString("COLUMN_TYPE"),
                IsPrimaryKey = reader.GetString("COLUMN_KEY") == "PRI",
                Nullable = reader.GetString("IS_NULLABLE") == "YES",
                DefaultValue = reader.IsDBNull("COLUMN_DEFAULT") ? null : reader.GetString("COLUMN_DEFAULT"),
                Description = reader.IsDBNull("COLUMN_COMMENT") || string.IsNullOrEmpty(reader.GetString("COLUMN_COMMENT"))
                    ? null
                    : reader.GetString("COLUMN_COMMENT"),
                Examples = Array.Empty<string>()
            });
        }

        return columns;
    }

    public override async Task<IReadOnlyList<string>> GetSampleDataAsync(
        string database,
        string table,
        string columnName,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var sampleLimit = limit ?? 3;

        try
        {
            var samples = new List<string>();
            var query = $"SELECT DISTINCT `{columnName}` FROM `{database}`.`{table}` WHERE `{columnName}` IS NOT NULL LIMIT @limit";

            await using var command = new MySqlCommand(query, _connection);
            command.Parameters.AddWithValue("@limit", sampleLimit);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var value = reader.GetValue(0)?.ToString();
                if (!string.IsNullOrEmpty(value) && value != "null")
                {
                    samples.Add(value);
                }
            }

            return samples;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to get sample data for {database}.{table}.{columnName}: {ex.Message}");
            return Array.Empty<string>();
        }
    }

    public override async Task<IReadOnlyList<string>> GetSampleInCsvFormatAsync(
        string database,
        string table,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var result = new List<string>();

        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var sampleLimit = limit ?? 3;

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);

            string csvHeader = string.Join(",", columns.Select(c => AlwaysEscapeCsv(c.Name)));
            result.Add(csvHeader);

            string selectAllColumnsPart = string.Join(", ", columns.Select(c => $"`{c.Name}`"));

            var query = $"SELECT {selectAllColumnsPart} FROM `{database}`.`{table}` LIMIT @limit";

            await using var command = new MySqlCommand(query, _connection);
            command.Parameters.AddWithValue("@limit", sampleLimit);


            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                List<string> csvRowValue = new List<string>();
                for (int i = 0; i < columns.Count; i++)
                {
                    if (!reader.IsDBNull(i))
                    {
                        var value = reader.GetValue(i)?.ToString();
                        csvRowValue.Add(AlwaysEscapeCsv(value));
                    }
                    else
                    {
                        csvRowValue.Add(AlwaysEscapeCsv(null));
                    }
                }
                result.Add(string.Join(",", csvRowValue));
            }

            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to get sample data for {database}.{table}: {ex.Message}");
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Batch retrieves column information for all tables (optimized performance).
    /// </summary>
    /// <param name="database">DatabaseName name</param>
    /// <param name="tables">List of table names</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Dictionary of column information grouped by table name</returns>
    public override async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsForAllTablesAsync(
        string database,
        IReadOnlyList<string> tables,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        if (tables.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<ColumnInfo>>();
        }

        // Build parameterized query with IN clause
        var placeholders = string.Join(",", tables.Select((_, i) => $"@table{i}"));
        var query = $@"
            SELECT 
                TABLE_NAME,
                COLUMN_NAME,
                DATA_TYPE,
                COLUMN_TYPE,
                IS_NULLABLE,
                COLUMN_KEY,
                COLUMN_DEFAULT,
                COLUMN_COMMENT,
                ORDINAL_POSITION
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @database AND TABLE_NAME IN ({placeholders})
            ORDER BY TABLE_NAME, ORDINAL_POSITION";

        await using var command = new MySqlCommand(query, _connection);
        command.Parameters.AddWithValue("@database", database);

        for (int i = 0; i < tables.Count; i++)
        {
            command.Parameters.AddWithValue($"@table{i}", tables[i]);
        }

        var columnsByTable = new Dictionary<string, List<ColumnInfo>>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var tableName = reader.GetString("TABLE_NAME");
            var columnInfo = new ColumnInfo
            {
                Name = reader.GetString("COLUMN_NAME"),
                Type = reader.GetString("COLUMN_TYPE"),
                IsPrimaryKey = reader.GetString("COLUMN_KEY") == "PRI",
                Nullable = reader.GetString("IS_NULLABLE") == "YES",
                DefaultValue = reader.IsDBNull("COLUMN_DEFAULT") ? null : reader.GetString("COLUMN_DEFAULT"),
                Description = reader.IsDBNull("COLUMN_COMMENT") || string.IsNullOrEmpty(reader.GetString("COLUMN_COMMENT"))
                    ? null
                    : reader.GetString("COLUMN_COMMENT"),
                Examples = Array.Empty<string>()
            };

            if (!columnsByTable.ContainsKey(tableName))
            {
                columnsByTable[tableName] = new List<ColumnInfo>();
            }
            columnsByTable[tableName].Add(columnInfo);
        }

        // Convert to IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>
        return columnsByTable.ToDictionary(kvp => kvp.Key, kvp => (IReadOnlyList<ColumnInfo>)kvp.Value);
    }

    /// <summary>
    /// Batch retrieves sample data for all columns in multiple tables (optimized performance).
    /// </summary>
    /// <param name="database">DatabaseName name</param>
    /// <param name="tableColumns">Dictionary mapping table names to column names</param>
    /// <param name="limit">Number of examples to retrieve per column</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Nested Dictionary: Dictionary&lt;tableName, Dictionary&lt;columnName, examples[]&gt;&gt;</returns>
    public override async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>> GetSampleDataBatchAsync(
        string database,
        IReadOnlyDictionary<string, IReadOnlyList<string>> tableColumns,
        int limit = 3,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        var result = new Dictionary<string, Dictionary<string, List<string>>>();

        // Build UNION ALL query for all table/column pairs
        var queries = new List<string>();

        foreach (var kvp in tableColumns)
        {
            var tableName = kvp.Key;
            var columns = kvp.Value;

            foreach (var columnName in columns)
            {
                queries.Add($@"
                    (SELECT '{tableName}' as _table_name, '{columnName}' as _column_name, 
                     CAST(`{columnName}` AS CHAR) as _value
                     FROM `{database}`.`{tableName}`
                     WHERE `{columnName}` IS NOT NULL
                     LIMIT {limit})");
            }
        }

        if (queries.Count == 0)
        {
            return new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>();
        }

        try
        {
            // Execute UNION ALL query
            var unionQuery = string.Join(" UNION ALL ", queries);
            await using var command = new MySqlCommand(unionQuery, _connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var tableName = reader.GetString("_table_name");
                var columnName = reader.GetString("_column_name");
                var value = reader.GetValue("_value")?.ToString() ?? string.Empty;

                if (!result.ContainsKey(tableName))
                {
                    result[tableName] = new Dictionary<string, List<string>>();
                }

                var tableMap = result[tableName];
                if (!tableMap.ContainsKey(columnName))
                {
                    tableMap[columnName] = new List<string>();
                }

                var examples = tableMap[columnName];
                if (!string.IsNullOrEmpty(value) && value != "null" && examples.Count < limit)
                {
                    examples.Add(value);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to get batch sample data: {ex.Message}");
        }

        // Convert to nested IReadOnlyDictionary
        return result.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyDictionary<string, IReadOnlyList<string>>)kvp.Value.ToDictionary(
                inner => inner.Key,
                inner => (IReadOnlyList<string>)inner.Value));
    }

    public override Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(new List<ForeignKeyInfo>());
    }

    public override async Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, string table, CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        try
        {
            var query = @"
                SELECT 
                    kcu.CONSTRAINT_NAME AS ForeignKeyName,
                    kcu.TABLE_SCHEMA AS SourceSchema,
                    kcu.TABLE_NAME AS SourceTable,
                    kcu.COLUMN_NAME AS SourceColumn,
                    kcu.REFERENCED_TABLE_SCHEMA AS TargetSchema,
                    kcu.REFERENCED_TABLE_NAME AS TargetTable,
                    kcu.REFERENCED_COLUMN_NAME AS TargetColumn,
                    kcu.ORDINAL_POSITION AS ColumnOrder,
                    rc.DELETE_RULE AS DeleteAction,
                    rc.UPDATE_RULE AS UpdateAction
                FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
                INNER JOIN INFORMATION_SCHEMA.REFERENTIAL_CONSTRAINTS rc
                    ON kcu.CONSTRAINT_NAME = rc.CONSTRAINT_NAME
                    AND kcu.TABLE_SCHEMA = rc.CONSTRAINT_SCHEMA
                WHERE kcu.TABLE_SCHEMA = @database 
                    AND kcu.TABLE_NAME = @table
                    AND kcu.REFERENCED_TABLE_NAME IS NOT NULL
                ORDER BY kcu.CONSTRAINT_NAME, kcu.ORDINAL_POSITION";

            await using var command = new MySqlCommand(query, _connection);
            command.Parameters.AddWithValue("@database", database);
            command.Parameters.AddWithValue("@table", table);

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(new ForeignKeyRow(
                    ForeignKeyName: reader.GetString("ForeignKeyName"),
                    SourceSchema: reader.GetString("SourceSchema"),
                    SourceTable: reader.GetString("SourceTable"),
                    SourceColumn: reader.GetString("SourceColumn"),
                    TargetSchema: reader.IsDBNull("TargetSchema") ? database : reader.GetString("TargetSchema"),
                    TargetTable: reader.GetString("TargetTable"),
                    TargetColumn: reader.GetString("TargetColumn"),
                    ColumnOrder: reader.GetInt32("ColumnOrder"),
                    DeleteAction: reader.GetString("DeleteAction"),
                    UpdateAction: reader.GetString("UpdateAction"),
                    IsDisabled: null,
                    IsNotTrusted: null,
                    Match: null));
            }

            return rows
                .GroupBy(row => new
                {
                    row.ForeignKeyName,
                    row.SourceSchema,
                    row.SourceTable,
                    row.TargetSchema,
                    row.TargetTable,
                    row.DeleteAction,
                    row.UpdateAction,
                    row.IsDisabled,
                    row.IsNotTrusted
                })
                .Select(group => new ForeignKeyInfo(
                    ForeignKeyName: group.Key.ForeignKeyName,
                    SourceSchema: group.Key.SourceSchema,
                    SourceTable: group.Key.SourceTable,
                    TargetSchema: group.Key.TargetSchema,
                    TargetTable: group.Key.TargetTable,
                    DeleteAction: group.Key.DeleteAction,
                    UpdateAction: group.Key.UpdateAction,
                    IsDisabled: group.Key.IsDisabled,
                    IsNotTrusted: group.Key.IsNotTrusted,
                    Match: null,
                    Columns: group
                        .OrderBy(row => row.ColumnOrder)
                        .Select(row => new ForeignKeyColumnInfo(
                            ColumnOrder: row.ColumnOrder,
                            SourceColumn: row.SourceColumn,
                            TargetColumn: row.TargetColumn))
                        .ToList()))
                .ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to get foreign keys for {database}.{table}: {ex.Message}");
            return new List<ForeignKeyInfo>();
        }
    }
}
