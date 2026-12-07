using Google.Protobuf.WellKnownTypes;
using Microsoft.Data.SqlClient;
using MSchemaDotNet.Types;
using System.Diagnostics.Tracing;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// Microsoft SQL Server database connector using Microsoft.Data.SqlClient.
/// </summary>
public sealed class SqlServerConnector : BaseConnector
{
    private SqlConnection? _connection;

    public SqlServerConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = _config.Host ?? "localhost",
            InitialCatalog = _config.DatabaseName ?? "master",
            TrustServerCertificate = true
        };

        // Use Windows Authentication or SQL Server Authentication
        if (!string.IsNullOrWhiteSpace(_config.User))
        {
            builder.UserID = _config.User;
            builder.Password = _config.Password ?? string.Empty;
            builder.IntegratedSecurity = false;
        }
        else
        {
            builder.IntegratedSecurity = true;
        }

        if( _config.Port.HasValue)
        {
            builder.DataSource = $"{builder.DataSource},{_config.Port.Value}";
        }

        _connection = new SqlConnection(builder.ToString());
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

        const string sql = """
            SELECT name 
            FROM sys.databases 
            WHERE name NOT IN ('master', 'tempdb', 'model', 'msdb')
            ORDER BY name
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;

        var databases = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            databases.Add(reader.GetString(0));
        }

        return databases;
    }

    public override async Task<IReadOnlyList<string>> GetTablesAsync(
        string database,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        const string sql = """
            SELECT TABLE_SCHEMA + '.' + TABLE_NAME AS FullTableName
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'BASE TABLE'
              AND TABLE_CATALOG = @database
            ORDER BY TABLE_SCHEMA, TABLE_NAME
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@database", database);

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

        // Parse schema and table name
        var (schemaName, tableName) = ParseTableName(table);

        const string sql = """
            SELECT 
                c.COLUMN_NAME,
                c.DATA_TYPE + 
                    CASE 
                        WHEN c.CHARACTER_MAXIMUM_LENGTH IS NOT NULL 
                        THEN '(' + CAST(c.CHARACTER_MAXIMUM_LENGTH AS VARCHAR) + ')' 
                        WHEN c.NUMERIC_PRECISION IS NOT NULL 
                        THEN '(' + CAST(c.NUMERIC_PRECISION AS VARCHAR) + ',' + CAST(c.NUMERIC_SCALE AS VARCHAR) + ')'
                        ELSE '' 
                    END AS DATA_TYPE,
                c.IS_NULLABLE,
                c.COLUMN_DEFAULT,
                CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS IS_PRIMARY_KEY
            FROM INFORMATION_SCHEMA.COLUMNS c
            LEFT JOIN (
                SELECT ku.TABLE_CATALOG, ku.TABLE_SCHEMA, ku.TABLE_NAME, ku.COLUMN_NAME
                FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE ku
                    ON tc.CONSTRAINT_TYPE = 'PRIMARY KEY' 
                    AND tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                    AND tc.TABLE_CATALOG = ku.TABLE_CATALOG
                    AND tc.TABLE_SCHEMA = ku.TABLE_SCHEMA
                    AND tc.TABLE_NAME = ku.TABLE_NAME
            ) pk ON c.TABLE_CATALOG = pk.TABLE_CATALOG
                AND c.TABLE_SCHEMA = pk.TABLE_SCHEMA
                AND c.TABLE_NAME = pk.TABLE_NAME
                AND c.COLUMN_NAME = pk.COLUMN_NAME
            WHERE c.TABLE_CATALOG = @database
              AND c.TABLE_SCHEMA = @schema
              AND c.TABLE_NAME = @table
            ORDER BY c.ORDINAL_POSITION
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@database", database);
        command.Parameters.AddWithValue("@schema", schemaName);
        command.Parameters.AddWithValue("@table", tableName);

        var columns = new List<ColumnInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var name = reader.GetString(0);
            var type = reader.GetString(1);
            var isNullable = reader.GetString(2);
            var defaultValue = reader.IsDBNull(3) ? null : reader.GetString(3);
            var isPrimaryKey = reader.GetInt32(4);

            columns.Add(new ColumnInfo
            {
                Name = name,
                Type = type,
                IsPrimaryKey = isPrimaryKey == 1,
                Nullable = isNullable.Equals("YES", StringComparison.OrdinalIgnoreCase),
                DefaultValue = defaultValue,
                Examples = Array.Empty<string>()
            });
        }

        return columns;
    }

    /// <summary>
    /// Get all the foreign keys in the database, including their source and target tables and columns.
    /// </summary>
    /// <param name="database">The name of the database.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A read-only list of foreign key information.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the database connection is not established.</exception>
    public override async Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string database,
        CancellationToken cancellationToken = default)
    {
        const string foreignKeysQuery =
        """
        SELECT
            fk.name AS ForeignKeyName,

            source_schema.name AS SourceSchema,
            source_table.name AS SourceTable,
            source_column.name AS SourceColumn,

            target_schema.name AS TargetSchema,
            target_table.name AS TargetTable,
            target_column.name AS TargetColumn,

            fkc.constraint_column_id AS ColumnOrder,

            fk.delete_referential_action_desc AS DeleteAction,
            fk.update_referential_action_desc AS UpdateAction,

            fk.is_disabled AS IsDisabled,
            fk.is_not_trusted AS IsNotTrusted

        FROM sys.foreign_keys AS fk

        INNER JOIN sys.foreign_key_columns AS fkc
            ON fkc.constraint_object_id = fk.object_id

        INNER JOIN sys.tables AS source_table
            ON source_table.object_id = fk.parent_object_id

        INNER JOIN sys.schemas AS source_schema
            ON source_schema.schema_id = source_table.schema_id

        INNER JOIN sys.columns AS source_column
            ON source_column.object_id = fkc.parent_object_id
            AND source_column.column_id = fkc.parent_column_id

        INNER JOIN sys.tables AS target_table
            ON target_table.object_id = fk.referenced_object_id

        INNER JOIN sys.schemas AS target_schema
            ON target_schema.schema_id = target_table.schema_id

        INNER JOIN sys.columns AS target_column
            ON target_column.object_id = fkc.referenced_object_id
            AND target_column.column_id = fkc.referenced_column_id

        ORDER BY
            source_schema.name,
            source_table.name,
            fk.name,
            fkc.constraint_column_id;
        """;

        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = foreignKeysQuery;

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var foreignKeyNameOrdinal = reader.GetOrdinal("ForeignKeyName");
            var sourceSchemaOrdinal = reader.GetOrdinal("SourceSchema");
            var sourceTableOrdinal = reader.GetOrdinal("SourceTable");
            var sourceColumnOrdinal = reader.GetOrdinal("SourceColumn");
            var targetSchemaOrdinal = reader.GetOrdinal("TargetSchema");
            var targetTableOrdinal = reader.GetOrdinal("TargetTable");
            var targetColumnOrdinal = reader.GetOrdinal("TargetColumn");
            var columnOrderOrdinal = reader.GetOrdinal("ColumnOrder");
            var deleteActionOrdinal = reader.GetOrdinal("DeleteAction");
            var updateActionOrdinal = reader.GetOrdinal("UpdateAction");
            var isDisabledOrdinal = reader.GetOrdinal("IsDisabled");
            var isNotTrustedOrdinal = reader.GetOrdinal("IsNotTrusted");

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
                        IsDisabled: reader.GetBoolean(isDisabledOrdinal),
                        IsNotTrusted: reader.GetBoolean(isNotTrustedOrdinal),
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
            Console.WriteLine($"Warning: Failed to get foreign keys: {ex.Message}");
            return new List<ForeignKeyInfo>();
        }
    }

    /// <summary>
    /// Récupère les informations sur les clés étrangères pour une table spécifiée de manière asynchrone.
    /// </summary>
    /// <param name="database">Nom de la base de données.</param>
    /// <param name="table">Nom de la table, éventuellement qualifié par le schéma.</param>
    /// <param name="cancellationToken">Jeton d'annulation pour annuler l'opération asynchrone.</param>
    /// <returns>Liste en lecture seule contenant les informations sur les clés étrangères de la table, ou une liste vide si une
    /// erreur se produit.</returns>
    /// <exception cref="InvalidOperationException">Levée lorsque la connexion à la base de données n'est pas établie.</exception>
    public override async Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string database,
        string table,
        CancellationToken cancellationToken = default)
    {
        const string foreignKeysQuery =
        """
        SELECT
            fk.name AS ForeignKeyName,

            source_schema.name AS SourceSchema,
            source_table.name AS SourceTable,
            source_column.name AS SourceColumn,

            target_schema.name AS TargetSchema,
            target_table.name AS TargetTable,
            target_column.name AS TargetColumn,

            fkc.constraint_column_id AS ColumnOrder,

            fk.delete_referential_action_desc AS DeleteAction,
            fk.update_referential_action_desc AS UpdateAction,

            fk.is_disabled AS IsDisabled,
            fk.is_not_trusted AS IsNotTrusted

        FROM sys.foreign_keys AS fk

        INNER JOIN sys.foreign_key_columns AS fkc
            ON fkc.constraint_object_id = fk.object_id

        INNER JOIN sys.tables AS source_table
            ON source_table.object_id = fk.parent_object_id

        INNER JOIN sys.schemas AS source_schema
            ON source_schema.schema_id = source_table.schema_id

        INNER JOIN sys.columns AS source_column
            ON source_column.object_id = fkc.parent_object_id
            AND source_column.column_id = fkc.parent_column_id

        INNER JOIN sys.tables AS target_table
            ON target_table.object_id = fk.referenced_object_id

        INNER JOIN sys.schemas AS target_schema
            ON target_schema.schema_id = target_table.schema_id

        INNER JOIN sys.columns AS target_column
            ON target_column.object_id = fkc.referenced_object_id
            AND target_column.column_id = fkc.referenced_column_id

        WHERE
            source_schema.name = @SchemaName
            AND source_table.name = @TableName

        ORDER BY
            source_schema.name,
            source_table.name,
            fk.name,
            fkc.constraint_column_id;
        """;

        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        // Parse schema and table name
        var (schemaName, tableName) = ParseTableName(table);

        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = foreignKeysQuery;
            command.Parameters.AddWithValue("@SchemaName", schemaName);
            command.Parameters.AddWithValue("@TableName", tableName);

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var foreignKeyNameOrdinal = reader.GetOrdinal("ForeignKeyName");
            var sourceSchemaOrdinal = reader.GetOrdinal("SourceSchema");
            var sourceTableOrdinal = reader.GetOrdinal("SourceTable");
            var sourceColumnOrdinal = reader.GetOrdinal("SourceColumn");
            var targetSchemaOrdinal = reader.GetOrdinal("TargetSchema");
            var targetTableOrdinal = reader.GetOrdinal("TargetTable");
            var targetColumnOrdinal = reader.GetOrdinal("TargetColumn");
            var columnOrderOrdinal = reader.GetOrdinal("ColumnOrder");
            var deleteActionOrdinal = reader.GetOrdinal("DeleteAction");
            var updateActionOrdinal = reader.GetOrdinal("UpdateAction");
            var isDisabledOrdinal = reader.GetOrdinal("IsDisabled");
            var isNotTrustedOrdinal = reader.GetOrdinal("IsNotTrusted");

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
                        IsDisabled: reader.GetBoolean(isDisabledOrdinal),
                        IsNotTrusted: reader.GetBoolean(isNotTrustedOrdinal),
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

        // Parse schema and table name
        var (schemaName, tableName) = ParseTableName(table);

        var limitValue = limit ?? 3;

        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = $"""
                SELECT DISTINCT TOP (@limit) {QuoteIdentifier(columnName)}
                FROM {QuoteIdentifier(database)}.{QuoteIdentifier(schemaName)}.{QuoteIdentifier(tableName)}
                WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                """;
            command.Parameters.AddWithValue("@limit", limitValue);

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

        // Parse schema and table name
        var (schemaName, tableName) = ParseTableName(table);

        var limitValue = limit ?? 3;

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);

            string csvHeader = string.Join(",", columns.Select(c => AlwaysEscapeCsv(c.Name)));
            result.Add(csvHeader);

            string selectAllColumnsPart = string.Join(", ", columns.Select(c => QuoteIdentifier(c.Name)));

            await using var command = _connection.CreateCommand();
            command.CommandText = $"""
                SELECT {selectAllColumnsPart}
                FROM {QuoteIdentifier(table)}
                LIMIT @limit
                """;
            command.Parameters.AddWithValue("@limit", limitValue);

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

        // SQL Server can efficiently query all tables at once using INFORMATION_SCHEMA
        const string sql = """
            SELECT 
                c.TABLE_SCHEMA + '.' + c.TABLE_NAME AS FullTableName,
                c.COLUMN_NAME,
                c.DATA_TYPE + 
                    CASE 
                        WHEN c.CHARACTER_MAXIMUM_LENGTH IS NOT NULL 
                        THEN '(' + CAST(c.CHARACTER_MAXIMUM_LENGTH AS VARCHAR) + ')' 
                        WHEN c.NUMERIC_PRECISION IS NOT NULL AND c.NUMERIC_SCALE IS NOT NULL
                        THEN '(' + CAST(c.NUMERIC_PRECISION AS VARCHAR) + ',' + CAST(c.NUMERIC_SCALE AS VARCHAR) + ')'
            			WHEN c.NUMERIC_PRECISION IS NOT NULL
                        THEN '(' + CAST(c.NUMERIC_PRECISION AS VARCHAR) + ')'
                        ELSE '' 
                    END AS DATA_TYPE,
                c.IS_NULLABLE,
                c.COLUMN_DEFAULT,
                CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS IS_PRIMARY_KEY,
                c.ORDINAL_POSITION
            FROM INFORMATION_SCHEMA.COLUMNS c
            LEFT JOIN (
                SELECT ku.TABLE_CATALOG, ku.TABLE_SCHEMA, ku.TABLE_NAME, ku.COLUMN_NAME
                FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE ku
                    ON tc.CONSTRAINT_TYPE = 'PRIMARY KEY' 
                    AND tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                    AND tc.TABLE_CATALOG = ku.TABLE_CATALOG
                    AND tc.TABLE_SCHEMA = ku.TABLE_SCHEMA
                    AND tc.TABLE_NAME = ku.TABLE_NAME
            ) pk ON c.TABLE_CATALOG = pk.TABLE_CATALOG
                AND c.TABLE_SCHEMA = pk.TABLE_SCHEMA
                AND c.TABLE_NAME = pk.TABLE_NAME
                AND c.COLUMN_NAME = pk.COLUMN_NAME
            WHERE c.TABLE_CATALOG = @database
            ORDER BY c.TABLE_SCHEMA, c.TABLE_NAME, c.ORDINAL_POSITION
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@database", database);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        string? currentTable = null;
        List<ColumnInfo>? currentColumns = null;

        while (await reader.ReadAsync(cancellationToken))
        {
            var fullTableName = reader.GetString(0);
            var columnName = reader.GetString(1);
            var dataType = reader.GetString(2);
            var isNullable = reader.GetString(3);
            var defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4);
            var isPrimaryKey = reader.GetInt32(5);

            // Check if we need to filter this table
            if (!tables.Contains(fullTableName))
            {
                continue;
            }

            if (currentTable != fullTableName)
            {
                if (currentTable != null && currentColumns != null)
                {
                    columnsByTable[currentTable] = currentColumns;
                }

                currentTable = fullTableName;
                currentColumns = new List<ColumnInfo>();
            }

            currentColumns?.Add(new ColumnInfo
            {
                Name = columnName,
                Type = dataType,
                IsPrimaryKey = isPrimaryKey == 1,
                Nullable = isNullable.Equals("YES", StringComparison.OrdinalIgnoreCase),
                DefaultValue = defaultValue,
                Examples = Array.Empty<string>()
            });
        }

        // Add the last table
        if (currentTable != null && currentColumns != null)
        {
            columnsByTable[currentTable] = currentColumns;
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
            var table = kvp.Key;
            var columns = kvp.Value;
            var tableMap = new Dictionary<string, IReadOnlyList<string>>();

            // Parse schema and table name
            var (schemaName, tableName) = ParseTableName(table);

            // Process each column
            foreach (var columnName in columns)
            {
                try
                {
                    await using var command = _connection.CreateCommand();
                    command.CommandText = $"""
                        SELECT DISTINCT TOP (@limit) {QuoteIdentifier(columnName)}
                        FROM {QuoteIdentifier(database)}.{QuoteIdentifier(schemaName)}.{QuoteIdentifier(tableName)}
                        WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                        """;
                    command.Parameters.AddWithValue("@limit", limit);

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

            result[$"{schemaName}.{tableName}"] = tableMap;
        }

        return result;
    }

    /// <summary>
    /// Quotes an identifier for safe use in SQL (prevents SQL injection).
    /// </summary>
    private static string QuoteIdentifier(string identifier)
    {
        // SQL Server uses square brackets for identifiers
        // Escape any existing right brackets by doubling them
        return $"[{identifier.Replace("]", "]]")}]";
    }

    /// <summary>
    /// Parses a table name that may include schema (e.g., "dbo.Users" or "Users").
    /// </summary>
    private static (string Schema, string Table) ParseTableName(string fullTableName)
    {
        var parts = fullTableName.Split('.');
        if (parts.Length == 2)
        {
            return (parts[0], parts[1]);
        }
        return ("dbo", fullTableName); // Default to dbo schema
    }

    /// <summary>
    /// Determines if a data type is binary (Oracle-specific).
    /// </summary>
    protected override bool IsBinaryType(string type)
    {
        string typeUpper = type.ToUpper();
        string[] binaryTypes = ["BINARY", "VARBINARY", "IMAGE"];
        return binaryTypes.Any(t => typeUpper.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Determines if a data type is text (Oracle-specific).
    /// </summary>
    protected override bool IsTextType(string type)
    {
        string typeUpper = type.ToUpper();
        string[] textTypes = ["CHAR", "TEXT", "VARCHAR", "NCHAR", "NTEXT", "NVARCHAR"];
        return textTypes.Any(t => typeUpper.Contains(t, StringComparison.OrdinalIgnoreCase));
    }
}
