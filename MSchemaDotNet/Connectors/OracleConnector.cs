using Oracle.ManagedDataAccess.Client;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// Oracle database connector using Oracle.ManagedDataAccess.Core.
/// </summary>
public sealed class OracleConnector : BaseConnector
{
    private OracleConnection? _connection;

    public OracleConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_config.Host))
        {
            throw new InvalidOperationException("Oracle requires host in config.Host");
        }

        var connectionStringBuilder = new OracleConnectionStringBuilder
        {
            DataSource = $"{_config.Host ?? "localhost"}:{_config.Port ?? 1521}",
            UserID = _config.User,
            Password = _config.Password
        };

        // If port is specified, include it in the data source
        connectionStringBuilder.DataSource = $"{_config.Host}:{_config.Port}";

        // If database (service name) is specified, append it
        if (!string.IsNullOrWhiteSpace(_config.DatabaseName))
        {
            connectionStringBuilder.DataSource = $"{connectionStringBuilder.DataSource}/{_config.DatabaseName}";
        }

        _connection = new OracleConnection(connectionStringBuilder.ToString());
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

        // In Oracle, schemas are analogous to databases
        // Query user schemas (excluding system schemas)
        const string sql = """
            SELECT username 
            FROM all_users 
            WHERE username NOT IN ('SYS', 'SYSTEM', 'DBSNMP', 'SYSMAN', 'OUTLN', 'MDSYS', 'ORDSYS', 
                                   'EXFSYS', 'DMSYS', 'WMSYS', 'CTXSYS', 'ANONYMOUS', 'XDB', 'XS$NULL',
                                   'ORDPLUGINS', 'OLAPSYS', 'FLOWS_FILES', 'APEX_PUBLIC_USER', 'SI_INFORMTN_SCHEMA')
            ORDER BY username
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;

        var schemas = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            schemas.Add(reader.GetString(0));
        }

        return schemas;
    }

    public override async Task<IReadOnlyList<string>> GetTablesAsync(
        string database,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        // In Oracle, database parameter is the schema name
        const string sql = """
            SELECT table_name 
            FROM all_tables 
            WHERE owner = :schema
            ORDER BY table_name
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(new OracleParameter("schema", database.ToUpperInvariant()));

        var tables = new List<string>();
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

        // Query column information from all_tab_columns and all_constraints
        const string sql = """
            SELECT 
                c.column_name,
                c.data_type || 
                    CASE 
                        WHEN c.data_type IN ('VARCHAR2', 'CHAR', 'NVARCHAR2', 'NCHAR') 
                        THEN '(' || c.data_length || ')' 
                        WHEN c.data_type = 'NUMBER' AND c.data_precision IS NOT NULL
                        THEN '(' || c.data_precision || 
                            CASE WHEN c.data_scale > 0 THEN ',' || c.data_scale ELSE '' END || ')'
                        ELSE '' 
                    END AS data_type,
                c.nullable,
                c.data_default,
                CASE WHEN pk.column_name IS NOT NULL THEN 1 ELSE 0 END AS is_primary_key
            FROM all_tab_columns c
            LEFT JOIN (
                SELECT acc.column_name, acc.table_name, acc.owner
                FROM all_constraints ac
                JOIN all_cons_columns acc ON ac.constraint_name = acc.constraint_name 
                    AND ac.owner = acc.owner
                WHERE ac.constraint_type = 'P'
            ) pk ON c.table_name = pk.table_name 
                AND c.column_name = pk.column_name 
                AND c.owner = pk.owner
            WHERE c.owner = :schema
                AND c.table_name = :tableName
            ORDER BY c.column_id
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(new OracleParameter("schema", database.ToUpperInvariant()));
        command.Parameters.Add(new OracleParameter("tableName", table.ToUpperInvariant()));

        var columns = new List<ColumnInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            var type = reader.GetString(1);
            var nullable = reader.GetString(2);
            var defaultValue = reader.IsDBNull(3) ? null : reader.GetString(3)?.Trim();
            var isPrimaryKey = reader.GetInt32(4);

            columns.Add(new ColumnInfo
            {
                Name = name,
                Type = type,
                IsPrimaryKey = isPrimaryKey == 1,
                Nullable = nullable == "Y",
                DefaultValue = defaultValue,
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

        var limitValue = limit ?? 3;

        try
        {
            await using var command = _connection.CreateCommand();
            // Oracle uses ROWNUM for limiting results and requires schema prefix
            command.CommandText = $"""
                SELECT DISTINCT {QuoteIdentifier(columnName)}
                FROM {QuoteIdentifier(database)}.{QuoteIdentifier(table)}
                WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                    AND ROWNUM <= :limit
                """;
            command.Parameters.Add(new OracleParameter("limit", limitValue));

            var examples = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    var value = reader.GetValue(0)?.ToString();
                    if (!string.IsNullOrEmpty(value) && value != "null")
                    {
                        examples.Add(value);
                    }
                }
            }

            return examples;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to get sample data for {database}.{table}.{columnName}: {ex.Message}");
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

        var limitValue = limit ?? 3;

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);

            string csvHeader = string.Join(",", columns.Select(c => AlwaysEscapeCsv(c.Name)));
            result.Add(csvHeader);

            string selectAllColumnsPart = string.Join(", ", columns.Select(c => QuoteIdentifier(c.Name)));

            await using var command = _connection.CreateCommand();
            // Oracle uses ROWNUM for limiting results and requires schema prefix
            command.CommandText = $"""
                SELECT {selectAllColumnsPart}
                FROM {QuoteIdentifier(database)}.{QuoteIdentifier(table)}
                WHERE ROWNUM <= :limit
                """;
            command.Parameters.Add(new OracleParameter("limit", limitValue));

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

        var columnsByTable = new Dictionary<string, IReadOnlyList<ColumnInfo>>();

        // Oracle can query all tables in one batch query
        var tableNames = string.Join(",", tables.Select(t => $"'{t.ToUpperInvariant()}'"));

        var sql = $"""
            SELECT 
                c.table_name,
                c.column_name,
                c.data_type || 
                    CASE 
                        WHEN c.data_type IN ('VARCHAR2', 'CHAR', 'NVARCHAR2', 'NCHAR') 
                        THEN '(' || c.data_length || ')' 
                        WHEN c.data_type = 'NUMBER' AND c.data_precision IS NOT NULL
                        THEN '(' || c.data_precision || 
                            CASE WHEN c.data_scale > 0 THEN ',' || c.data_scale ELSE '' END || ')'
                        ELSE '' 
                    END AS data_type,
                c.nullable,
                c.data_default,
                CASE WHEN pk.column_name IS NOT NULL THEN 1 ELSE 0 END AS is_primary_key,
                c.column_id
            FROM all_tab_columns c
            LEFT JOIN (
                SELECT acc.column_name, acc.table_name, acc.owner
                FROM all_constraints ac
                JOIN all_cons_columns acc ON ac.constraint_name = acc.constraint_name 
                    AND ac.owner = acc.owner
                WHERE ac.constraint_type = 'P'
            ) pk ON c.table_name = pk.table_name 
                AND c.column_name = pk.column_name 
                AND c.owner = pk.owner
            WHERE c.owner = :schema
                AND c.table_name IN ({tableNames})
            ORDER BY c.table_name, c.column_id
            """;

        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("schema", database.ToUpperInvariant()));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            string? currentTable = null;
            List<ColumnInfo>? currentColumns = null;

            while (await reader.ReadAsync(cancellationToken))
            {
                var tableName = reader.GetString(0);
                var columnName = reader.GetString(1);
                var type = reader.GetString(2);
                var nullable = reader.GetString(3);
                var defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4)?.Trim();
                var isPrimaryKey = reader.GetInt32(5);

                if (currentTable != tableName)
                {
                    if (currentTable != null && currentColumns != null)
                    {
                        columnsByTable[currentTable] = currentColumns;
                    }
                    currentTable = tableName;
                    currentColumns = new List<ColumnInfo>();
                }

                currentColumns?.Add(new ColumnInfo
                {
                    Name = columnName,
                    Type = type,
                    IsPrimaryKey = isPrimaryKey == 1,
                    Nullable = nullable == "Y",
                    DefaultValue = defaultValue,
                    Examples = Array.Empty<string>()
                });
            }

            // Add the last table
            if (currentTable != null && currentColumns != null)
            {
                columnsByTable[currentTable] = currentColumns;
            }

            // Ensure all requested tables are present (even if empty)
            foreach (var table in tables)
            {
                if (!columnsByTable.ContainsKey(table.ToUpperInvariant()))
                {
                    columnsByTable[table] = Array.Empty<ColumnInfo>();
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to batch retrieve columns: {ex.Message}");
            // Fallback to individual queries
            foreach (var tableName in tables)
            {
                try
                {
                    columnsByTable[tableName] = await GetColumnsAsync(database, tableName, cancellationToken);
                }
                catch
                {
                    columnsByTable[tableName] = Array.Empty<ColumnInfo>();
                }
            }
        }

        return columnsByTable;
    }

    /// <summary>
    /// Batch retrieves sample data for all columns in multiple tables (optimized performance).
    /// </summary>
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

        var result = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>();

        // Process each table
        foreach (var kvp in tableColumns)
        {
            var tableName = kvp.Key;
            var columns = kvp.Value;
            var tableMap = new Dictionary<string, IReadOnlyList<string>>();

            // Process each column
            foreach (var columnName in columns)
            {
                try
                {
                    await using var command = _connection.CreateCommand();
                    command.CommandText = $"""
                        SELECT DISTINCT {QuoteIdentifier(columnName)}
                        FROM {QuoteIdentifier(database)}.{QuoteIdentifier(tableName)}
                        WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                            AND ROWNUM <= :limit
                        """;
                    command.Parameters.Add(new OracleParameter("limit", limit));

                    var examples = new List<string>();
                    await using var reader = await command.ExecuteReaderAsync(cancellationToken);

                    while (await reader.ReadAsync(cancellationToken))
                    {
                        if (!reader.IsDBNull(0))
                        {
                            var value = reader.GetValue(0)?.ToString();
                            if (!string.IsNullOrEmpty(value) && value != "null")
                            {
                                examples.Add(value);
                            }
                        }
                    }

                    tableMap[columnName] = examples;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Warning: Failed to get sample data for {tableName}.{columnName}: {ex.Message}");
                    tableMap[columnName] = Array.Empty<string>();
                }
            }

            result[tableName] = tableMap;
        }

        return result;
    }

    /// <summary>
    /// Quotes an identifier for safe use in SQL (prevents SQL injection).
    /// </summary>
    private static string QuoteIdentifier(string identifier)
    {
        // Oracle uses double quotes for case-sensitive identifiers
        // Escape any existing double quotes by doubling them
        return $"\"{identifier.Replace("\"", "\"\"")}\"";
    }

    public override Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(new List<ForeignKeyInfo>());
    }

    /// <summary>
    /// Récupère les informations sur les clés étrangères pour une table spécifiée de manière asynchrone.
    /// </summary>
    /// <param name="database">Nom du schéma Oracle.</param>
    /// <param name="table">Nom de la table.</param>
    /// <param name="cancellationToken">Jeton d'annulation pour annuler l'opération asynchrone.</param>
    /// <returns>Liste en lecture seule contenant les informations sur les clés étrangères de la table, ou une liste vide si une
    /// erreur se produit.</returns>
    /// <exception cref="InvalidOperationException">Levée lorsque la connexion à la base de données n'est pas établie.</exception>
    public override async Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, string table, CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        try
        {
            // Query Oracle system views to get foreign key information
            const string sql = """
                SELECT 
                    ac.constraint_name AS foreign_key_name,
                    ac.owner AS source_schema,
                    ac.table_name AS source_table,
                    acc.column_name AS source_column,
                    ac_pk.owner AS target_schema,
                    ac_pk.table_name AS target_table,
                    acc_pk.column_name AS target_column,
                    acc.position AS column_order,
                    ac.delete_rule AS delete_action,
                    'NO ACTION' AS update_action,
                    ac.status AS status
                FROM all_constraints ac
                JOIN all_cons_columns acc 
                    ON ac.constraint_name = acc.constraint_name 
                    AND ac.owner = acc.owner
                JOIN all_constraints ac_pk 
                    ON ac.r_constraint_name = ac_pk.constraint_name
                    AND ac.r_owner = ac_pk.owner
                JOIN all_cons_columns acc_pk 
                    ON ac_pk.constraint_name = acc_pk.constraint_name 
                    AND ac_pk.owner = acc_pk.owner
                    AND acc.position = acc_pk.position
                WHERE ac.constraint_type = 'R'
                    AND ac.owner = :schema
                    AND ac.table_name = :tableName
                ORDER BY ac.constraint_name, acc.position
                """;

            await using var command = _connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("schema", database.ToUpperInvariant()));
            command.Parameters.Add(new OracleParameter("tableName", table.ToUpperInvariant()));

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var foreignKeyName = reader.GetString(0);
                var sourceSchema = reader.GetString(1);
                var sourceTable = reader.GetString(2);
                var sourceColumn = reader.GetString(3);
                var targetSchema = reader.GetString(4);
                var targetTable = reader.GetString(5);
                var targetColumn = reader.GetString(6);
                var columnOrder = reader.GetInt32(7);
                var deleteAction = reader.GetString(8);
                var updateAction = reader.GetString(9);
                var status = reader.GetString(10);

                rows.Add(new ForeignKeyRow(
                    ForeignKeyName: foreignKeyName,
                    SourceSchema: sourceSchema,
                    SourceTable: sourceTable,
                    SourceColumn: sourceColumn,
                    TargetSchema: targetSchema,
                    TargetTable: targetTable,
                    TargetColumn: targetColumn,
                    ColumnOrder: columnOrder,
                    DeleteAction: deleteAction,
                    UpdateAction: updateAction,
                    IsDisabled: status == "DISABLED",
                    IsNotTrusted: null,
                    Match: null));
            }

            // Group by foreign key constraint and create ForeignKeyInfo objects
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
