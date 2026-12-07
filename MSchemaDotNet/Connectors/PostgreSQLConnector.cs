using MSchemaDotNet.Types;
using Npgsql;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// PostgreSQL database connector using Npgsql driver.
/// </summary>
public class PostgreSQLConnector : BaseConnector
{
    private NpgsqlConnection? _connection;

    public PostgreSQLConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder
        {
            Host = _config.Host,
            Port = _config.Port ?? 5432,
            Username = _config.User ?? "postgres",
            Password = _config.Password ?? "",
            Database = _config.DatabaseName ?? "postgres"
        };

        _connection = new NpgsqlConnection(connectionStringBuilder.ToString());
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
        const string query = "SELECT datname FROM pg_database WHERE datistemplate = false";

        await using var command = new NpgsqlCommand(query, _connection);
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
        const string query = "SELECT tablename FROM pg_tables WHERE schemaname = 'public'";

        await using var command = new NpgsqlCommand(query, _connection);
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
        const string query = @"
            SELECT 
                c.column_name,
                c.data_type,
                c.udt_name,
                c.is_nullable,
                c.column_default,
                tc.constraint_type,
                pgd.description
            FROM information_schema.columns c
            LEFT JOIN information_schema.key_column_usage kcu 
                ON c.table_name = kcu.table_name AND c.column_name = kcu.column_name
            LEFT JOIN information_schema.table_constraints tc 
                ON kcu.constraint_name = tc.constraint_name AND tc.constraint_type = 'PRIMARY KEY'
            LEFT JOIN pg_catalog.pg_statio_all_tables st
                ON c.table_name = st.relname
            LEFT JOIN pg_catalog.pg_description pgd
                ON pgd.objoid = st.relid AND pgd.objsubid = c.ordinal_position
            WHERE c.table_name = $1
            ORDER BY c.ordinal_position";

        await using var command = new NpgsqlCommand(query, _connection);
        command.Parameters.AddWithValue(table);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(new ColumnInfo
            {
                Name = reader.GetString(0),
                Type = reader.GetString(1),
                IsPrimaryKey = !reader.IsDBNull(5) && reader.GetString(5) == "PRIMARY KEY",
                Nullable = reader.GetString(3) == "YES",
                DefaultValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                Description = reader.IsDBNull(6) ? null : reader.GetString(6),
                Examples = new List<string>()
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

        var samples = new List<string>();
        var limitValue = limit ?? 3;

        try
        {
            var query = $@"SELECT DISTINCT ""{columnName}"" FROM ""{table}"" WHERE ""{columnName}"" IS NOT NULL LIMIT $1";

            await using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue(limitValue);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var value = reader.GetValue(0)?.ToString();
                if (!string.IsNullOrEmpty(value) && value != "null")
                {
                    samples.Add(value);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to get sample data for {database}.{table}.{columnName}: {ex.Message}");
        }

        return samples;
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

        var limitValue = limit ?? 3;

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);

            string csvHeader = string.Join(",", columns.Select(c => AlwaysEscapeCsv(c.Name)));
            result.Add(csvHeader);

            string selectAllColumnsPart = string.Join(", ", columns.Select(c => $@"""{c.Name}"""));

            var query = $@"SELECT {selectAllColumnsPart} FROM ""{table}"" LIMIT $1";

            await using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue(limitValue);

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
    /// Batch retrieves column information for all tables (performance optimization).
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

        const string query = @"
            SELECT 
                c.table_name,
                c.column_name,
                c.data_type,
                c.udt_name,
                c.is_nullable,
                c.column_default,
                c.ordinal_position,
                tc.constraint_type,
                pgd.description
            FROM information_schema.columns c
            LEFT JOIN information_schema.key_column_usage kcu 
                ON c.table_name = kcu.table_name AND c.column_name = kcu.column_name
            LEFT JOIN information_schema.table_constraints tc 
                ON kcu.constraint_name = tc.constraint_name AND tc.constraint_type = 'PRIMARY KEY'
            LEFT JOIN pg_catalog.pg_statio_all_tables st
                ON c.table_name = st.relname
            LEFT JOIN pg_catalog.pg_description pgd
                ON pgd.objoid = st.relid AND pgd.objsubid = c.ordinal_position
            WHERE c.table_name = ANY($1)
            ORDER BY c.table_name, c.ordinal_position";

        await using var command = new NpgsqlCommand(query, _connection);
        command.Parameters.AddWithValue(tables.ToArray());

        var columnsByTable = new Dictionary<string, List<ColumnInfo>>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var tableName = reader.GetString(0);
            var columnInfo = new ColumnInfo
            {
                Name = reader.GetString(1),
                Type = reader.GetString(2),
                IsPrimaryKey = !reader.IsDBNull(7) && reader.GetString(7) == "PRIMARY KEY",
                Nullable = reader.GetString(4) == "YES",
                DefaultValue = reader.IsDBNull(5) ? null : reader.GetString(5),
                Description = reader.IsDBNull(8) ? null : reader.GetString(8),
                Examples = new List<string>()
            };

            if (!columnsByTable.ContainsKey(tableName))
            {
                columnsByTable[tableName] = new List<ColumnInfo>();
            }

            columnsByTable[tableName].Add(columnInfo);
        }

        return columnsByTable.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyList<ColumnInfo>)kvp.Value);
    }

    /// <summary>
    /// Batch retrieves sample data for all columns in multiple tables (performance optimization).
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

        // Build UNION ALL query for each table/column
        var queries = new List<string>();

        foreach (var (tableName, columns) in tableColumns)
        {
            foreach (var columnName in columns)
            {
                queries.Add($@"
                    SELECT '{tableName}' as _table_name, '{columnName}' as _column_name, 
                           ""{columnName}""::text as _value
                    FROM ""{tableName}""
                    WHERE ""{columnName}"" IS NOT NULL
                    LIMIT {limit}");
            }
        }

        if (queries.Count == 0)
        {
            return new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>();
        }

        try
        {
            // Merge all queries with UNION ALL
            var unionQuery = string.Join(" UNION ALL ", queries);

            await using var command = new NpgsqlCommand(unionQuery, _connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var tableName = reader.GetString(0);
                var columnName = reader.GetString(1);
                var value = reader.GetString(2);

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

        return result.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyDictionary<string, IReadOnlyList<string>>)kvp.Value.ToDictionary(
                ck => ck.Key,
                ck => (IReadOnlyList<string>)ck.Value));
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
            const string query = @"
                SELECT 
                    tc.constraint_name AS foreign_key_name,
                    tc.table_schema AS source_schema,
                    tc.table_name AS source_table,
                    kcu.column_name AS source_column,
                    kcu.ordinal_position AS column_order,
                    ccu.table_schema AS target_schema,
                    ccu.table_name AS target_table,
                    ccu.column_name AS target_column,
                    rc.update_rule AS update_action,
                    rc.delete_rule AS delete_action
                FROM information_schema.table_constraints AS tc
                JOIN information_schema.key_column_usage AS kcu
                    ON tc.constraint_name = kcu.constraint_name
                    AND tc.table_schema = kcu.table_schema
                JOIN information_schema.constraint_column_usage AS ccu
                    ON ccu.constraint_name = tc.constraint_name
                    AND ccu.table_schema = tc.table_schema
                JOIN information_schema.referential_constraints AS rc
                    ON tc.constraint_name = rc.constraint_name
                    AND tc.table_schema = rc.constraint_schema
                WHERE tc.constraint_type = 'FOREIGN KEY'
                    AND tc.table_name = $1
                ORDER BY tc.constraint_name, kcu.ordinal_position";

            await using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue(table);

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var foreignKeyNameOrdinal = reader.GetOrdinal("foreign_key_name");
            var sourceSchemaOrdinal = reader.GetOrdinal("source_schema");
            var sourceTableOrdinal = reader.GetOrdinal("source_table");
            var sourceColumnOrdinal = reader.GetOrdinal("source_column");
            var columnOrderOrdinal = reader.GetOrdinal("column_order");
            var targetSchemaOrdinal = reader.GetOrdinal("target_schema");
            var targetTableOrdinal = reader.GetOrdinal("target_table");
            var targetColumnOrdinal = reader.GetOrdinal("target_column");
            var updateActionOrdinal = reader.GetOrdinal("update_action");
            var deleteActionOrdinal = reader.GetOrdinal("delete_action");

            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(
                    new ForeignKeyRow(
                        ForeignKeyName: reader.GetString(foreignKeyNameOrdinal),
                        SourceSchema: reader.GetString(sourceSchemaOrdinal),
                        SourceTable: reader.GetString(sourceTableOrdinal),
                        SourceColumn: reader.GetString(sourceColumnOrdinal),
                        TargetSchema: reader.GetString(targetSchemaOrdinal),
                        TargetTable: reader.GetString(targetTableOrdinal),
                        TargetColumn: reader.GetString(targetColumnOrdinal),
                        ColumnOrder: reader.GetInt32(columnOrderOrdinal),
                        DeleteAction: reader.GetString(deleteActionOrdinal),
                        UpdateAction: reader.GetString(updateActionOrdinal),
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
                    row.IsNotTrusted,
                    row.Match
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
                    Match: group.Key.Match,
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
