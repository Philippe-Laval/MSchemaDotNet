using Google.Protobuf.WellKnownTypes;
using MSchemaDotNet.Types;
using Oracle.ManagedDataAccess.Client;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// OceanBase Oracle mode connector using Oracle.ManagedDataAccess.Client.
/// </summary>
public sealed class OceanBaseOracleConnector : BaseConnector
{
    private OracleConnection? _connection;

    public OceanBaseOracleConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var connectionString = new OracleConnectionStringBuilder
            {
                DataSource = $"{_config.Host ?? "localhost"}:{_config.Port ?? 2883}",
                UserID = _config.User ?? "root",
                Password = _config.Password ?? ""
            }.ToString();

            _connection = new OracleConnection(connectionString);
            await _connection.OpenAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Failed to connect to OceanBase. Please ensure:\n" +
                "1. Oracle.ManagedDataAccess.Core package is installed\n" +
                "2. OceanBase server is running and accessible\n" +
                $"Original error: {ex.Message}",
                ex);
        }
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

        // Oracle mode: get all user schemas
        const string sql = """
            SELECT username FROM all_users 
            WHERE username NOT IN (
                'SYS', 'SYSTEM', 'OUTLN', 'DIP', 'ORACLE_OCM', 
                'XDB', 'DBSNMP', 'APPQOSSYS', 'WMSYS', 'EXFSYS',
                'CTXSYS', 'MDSYS', 'OLAPSYS', 'FLOWS_FILES', 'APEX_PUBLIC_USER',
                'XS$NULL', 'LBACSYS', 'DVSYS', 'DVF', 'AUDSYS', 'GSMADMIN_INTERNAL'
            ) 
            ORDER BY username
            """;

        await using var command = new OracleCommand(sql, _connection);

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

        // Oracle mode: get table list from specified schema
        const string sql = """
            SELECT table_name 
            FROM all_tables 
            WHERE owner = :schema 
            ORDER BY table_name
            """;

        await using var command = new OracleCommand(sql, _connection);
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

        var schemaUpper = database.ToUpperInvariant();
        var tableUpper = table.ToUpperInvariant();

        // Query column information
        const string columnSql = """
            SELECT 
                c.column_name,
                c.data_type,
                c.data_length,
                c.data_precision,
                c.data_scale,
                c.nullable,
                c.data_default,
                com.comments
            FROM all_tab_columns c
            LEFT JOIN all_col_comments com 
                ON c.owner = com.owner 
                AND c.table_name = com.table_name 
                AND c.column_name = com.column_name
            WHERE c.owner = :schema AND c.table_name = :tableName
            ORDER BY c.column_id
            """;

        await using var columnCmd = new OracleCommand(columnSql, _connection);
        columnCmd.Parameters.Add(new OracleParameter("schema", schemaUpper));
        columnCmd.Parameters.Add(new OracleParameter("tableName", tableUpper));

        var columnRows = new List<OracleColumnRow>();
        await using (var reader = await columnCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                columnRows.Add(new OracleColumnRow
                {
                    ColumnName = reader.GetString(0),
                    DataType = reader.GetString(1),
                    DataLength = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                    DataPrecision = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    DataScale = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    Nullable = reader.GetString(5),
                    DataDefault = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Comments = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }
        }

        // Query primary key information
        const string pkSql = """
            SELECT cc.column_name
            FROM all_constraints c
            JOIN all_cons_columns cc 
                ON c.owner = cc.owner 
                AND c.constraint_name = cc.constraint_name
            WHERE c.owner = :schema 
                AND c.table_name = :tableName 
                AND c.constraint_type = 'P'
            """;

        await using var pkCmd = new OracleCommand(pkSql, _connection);
        pkCmd.Parameters.Add(new OracleParameter("schema", schemaUpper));
        pkCmd.Parameters.Add(new OracleParameter("tableName", tableUpper));

        var primaryKeys = new HashSet<string>();
        await using (var reader = await pkCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                primaryKeys.Add(reader.GetString(0));
            }
        }

        // Build ColumnInfo list
        return columnRows.Select(row =>
        {
            var fullType = BuildOracleType(row.DataType, row.DataPrecision, row.DataScale, row.DataLength);

            return new ColumnInfo
            {
                Name = row.ColumnName,
                Type = fullType,
                IsPrimaryKey = primaryKeys.Contains(row.ColumnName),
                Nullable = row.Nullable == "Y",
                DefaultValue = row.DataDefault,
                Description = row.Comments,
                Examples = Array.Empty<string>()
            };
        }).ToList();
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
            // Oracle uses ROWNUM for limiting
            var sql = $"""
                SELECT DISTINCT "{columnName}" 
                FROM "{database.ToUpperInvariant()}"."{table.ToUpperInvariant()}" 
                WHERE "{columnName}" IS NOT NULL 
                AND ROWNUM <= :limit
                """;

            await using var command = new OracleCommand(sql, _connection);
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

            string selectAllColumnsPart = string.Join(", ", columns.Select(c => $"\"{c.Name}\""));

            // Oracle uses ROWNUM for limiting
            var sql = $"""
                SELECT {selectAllColumnsPart} 
                FROM "{database.ToUpperInvariant()}"."{table.ToUpperInvariant()}" 
                WHERE ROWNUM <= :limit
                """;

            await using var command = new OracleCommand(sql, _connection);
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

        var schemaUpper = database.ToUpperInvariant();
        var tablesUpper = tables.Select(t => t.ToUpperInvariant()).ToList();

        // Build IN clause placeholders
        var placeholders = string.Join(",", tablesUpper.Select((_, i) => $":table{i}"));

        // Query all column information at once
        var columnSql = $"""
            SELECT 
                c.table_name,
                c.column_name,
                c.data_type,
                c.data_length,
                c.data_precision,
                c.data_scale,
                c.nullable,
                c.data_default,
                c.column_id,
                com.comments
            FROM all_tab_columns c
            LEFT JOIN all_col_comments com 
                ON c.owner = com.owner 
                AND c.table_name = com.table_name 
                AND c.column_name = com.column_name
            WHERE c.owner = :schema AND c.table_name IN ({placeholders})
            ORDER BY c.table_name, c.column_id
            """;

        await using var columnCmd = new OracleCommand(columnSql, _connection);
        columnCmd.Parameters.Add(new OracleParameter("schema", schemaUpper));
        for (int i = 0; i < tablesUpper.Count; i++)
        {
            columnCmd.Parameters.Add(new OracleParameter($"table{i}", tablesUpper[i]));
        }

        var allColumnRows = new List<(string TableName, OracleColumnRow Row)>();
        await using (var reader = await columnCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                allColumnRows.Add((
                    reader.GetString(0),
                    new OracleColumnRow
                    {
                        ColumnName = reader.GetString(1),
                        DataType = reader.GetString(2),
                        DataLength = reader.IsDBNull(3) ? null : reader.GetInt64(3),
                        DataPrecision = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                        DataScale = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                        Nullable = reader.GetString(6),
                        DataDefault = reader.IsDBNull(7) ? null : reader.GetString(7),
                        Comments = reader.IsDBNull(9) ? null : reader.GetString(9)
                    }
                ));
            }
        }

        // Query all primary key information at once
        var pkSql = $"""
            SELECT c.table_name, cc.column_name
            FROM all_constraints c
            JOIN all_cons_columns cc 
                ON c.owner = cc.owner 
                AND c.constraint_name = cc.constraint_name
            WHERE c.owner = :schema 
                AND c.table_name IN ({placeholders})
                AND c.constraint_type = 'P'
            """;

        await using var pkCmd = new OracleCommand(pkSql, _connection);
        pkCmd.Parameters.Add(new OracleParameter("schema", schemaUpper));
        for (int i = 0; i < tablesUpper.Count; i++)
        {
            pkCmd.Parameters.Add(new OracleParameter($"table{i}", tablesUpper[i]));
        }

        var primaryKeysByTable = new Dictionary<string, HashSet<string>>();
        await using (var reader = await pkCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var tableName = reader.GetString(0);
                var columnName = reader.GetString(1);

                if (!primaryKeysByTable.ContainsKey(tableName))
                {
                    primaryKeysByTable[tableName] = new HashSet<string>();
                }
                primaryKeysByTable[tableName].Add(columnName);
            }
        }

        // Group columns by table
        var columnsByTable = new Dictionary<string, IReadOnlyList<ColumnInfo>>();
        foreach (var tableGroup in allColumnRows.GroupBy(x => x.TableName))
        {
            var tableName = tableGroup.Key;
            var primaryKeys = primaryKeysByTable.GetValueOrDefault(tableName) ?? new HashSet<string>();

            var columns = tableGroup.Select(x =>
            {
                var fullType = BuildOracleType(x.Row.DataType, x.Row.DataPrecision, x.Row.DataScale, x.Row.DataLength);

                return new ColumnInfo
                {
                    Name = x.Row.ColumnName,
                    Type = fullType,
                    IsPrimaryKey = primaryKeys.Contains(x.Row.ColumnName),
                    Nullable = x.Row.Nullable == "Y",
                    DefaultValue = x.Row.DataDefault,
                    Description = x.Row.Comments,
                    Examples = Array.Empty<string>()
                };
            }).ToList();

            columnsByTable[tableName] = columns;
        }

        return columnsByTable;
    }

    /// <summary>
    /// Determines if a data type is binary (Oracle-specific).
    /// </summary>
    protected override bool IsBinaryType(string type)
    {
        string typeUpper = type.ToUpper();
        string[] binaryTypes = ["BLOB", "RAW", "LONG RAW", "BFILE"];
        return binaryTypes.Any(t => typeUpper.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Determines if a data type is text (Oracle-specific).
    /// </summary>
    protected override bool IsTextType(string type)
    {
        string typeUpper = type.ToUpper();
        string[] textTypes = ["CLOB", "NCLOB", "LONG"];
        return textTypes.Any(t => typeUpper.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Builds complete Oracle type string from metadata.
    /// </summary>
    private static string BuildOracleType(string dataType, int? dataPrecision, int? dataScale, long? dataLength)
    {
        if (dataPrecision.HasValue && dataScale.HasValue)
        {
            return $"{dataType}({dataPrecision},{dataScale})";
        }
        else if (dataPrecision.HasValue)
        {
            return $"{dataType}({dataPrecision})";
        }
        else if (dataLength.HasValue && !IsSimpleType(dataType))
        {
            return $"{dataType}({dataLength})";
        }

        return dataType;
    }

    /// <summary>
    /// Checks if type doesn't need length/precision info.
    /// </summary>
    private static bool IsSimpleType(string dataType)
    {
        string[] simpleTypes = ["DATE", "TIMESTAMP", "CLOB", "BLOB", "NCLOB"];
        return simpleTypes.Contains(dataType, StringComparer.OrdinalIgnoreCase);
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

        var schemaUpper = database.ToUpperInvariant();
        var tableUpper = table.ToUpperInvariant();

        try
        {
            // Query foreign key information from Oracle system views
            const string sql = """
                SELECT 
                    c.constraint_name,
                    c.owner as source_schema,
                    c.table_name as source_table,
                    cc.column_name as source_column,
                    r.owner as target_schema,
                    r.table_name as target_table,
                    rc.column_name as target_column,
                    cc.position as column_order,
                    c.delete_rule,
                    c.status
                FROM all_constraints c
                JOIN all_cons_columns cc 
                    ON c.owner = cc.owner 
                    AND c.constraint_name = cc.constraint_name
                JOIN all_constraints r 
                    ON c.r_owner = r.owner 
                    AND c.r_constraint_name = r.constraint_name
                JOIN all_cons_columns rc 
                    ON r.owner = rc.owner 
                    AND r.constraint_name = rc.constraint_name
                    AND cc.position = rc.position
                WHERE c.constraint_type = 'R'
                    AND c.owner = :schema
                    AND c.table_name = :tableName
                ORDER BY c.constraint_name, cc.position
                """;

            await using var command = new OracleCommand(sql, _connection);
            command.Parameters.Add(new OracleParameter("schema", schemaUpper));
            command.Parameters.Add(new OracleParameter("tableName", tableUpper));

            var rows = new List<ForeignKeyRow>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var deleteRule = reader.GetString(8);
                var status = reader.GetString(9);

                rows.Add(new ForeignKeyRow(
                    ForeignKeyName: reader.GetString(0),
                    SourceSchema: reader.GetString(1),
                    SourceTable: reader.GetString(2),
                    SourceColumn: reader.GetString(3),
                    TargetSchema: reader.GetString(4),
                    TargetTable: reader.GetString(5),
                    TargetColumn: reader.GetString(6),
                    ColumnOrder: reader.GetInt32(7),
                    DeleteAction: MapOracleDeleteRule(deleteRule),
                    UpdateAction: "NO ACTION", // Oracle doesn't support ON UPDATE actions
                    IsDisabled: status == "DISABLED",
                    IsNotTrusted: null,
                    Match: null));
            }

            // Group rows by foreign key name and aggregate columns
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

    /// <summary>
    /// Maps Oracle DELETE_RULE to standard foreign key action.
    /// </summary>
    private static string MapOracleDeleteRule(string deleteRule)
    {
        return deleteRule switch
        {
            "CASCADE" => "CASCADE",
            "SET NULL" => "SET NULL",
            "NO ACTION" => "NO ACTION",
            _ => "NO ACTION"
        };
    }

    /// <summary>
    /// Helper record for storing Oracle column metadata.
    /// </summary>
    private sealed record OracleColumnRow
    {
        public required string ColumnName { get; init; }
        public required string DataType { get; init; }
        public long? DataLength { get; init; }
        public int? DataPrecision { get; init; }
        public int? DataScale { get; init; }
        public required string Nullable { get; init; }
        public string? DataDefault { get; init; }
        public string? Comments { get; init; }
    }
}
