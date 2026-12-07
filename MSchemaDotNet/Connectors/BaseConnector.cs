using MSchemaDotNet.Types;

namespace MSchemaDotNet.Connectors;

/// <summary>
/// Abstract base class that defines the methods all database connectors must implement.
/// </summary>
public abstract class BaseConnector
{
    protected readonly DatabaseConfig _config;

    protected BaseConnector(DatabaseConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Connects to the database.
    /// </summary>
    public abstract Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Disconnects from the database.
    /// </summary>
    public abstract Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all databases.
    /// </summary>
    public abstract Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all tables in the specified database.
    /// </summary>
    public abstract Task<IReadOnlyList<string>> GetTablesAsync(string database, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the column information for a table.
    /// </summary>
    public abstract Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string database,
        string table,
        CancellationToken cancellationToken = default);

    public abstract Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string database,
        CancellationToken cancellationToken = default);

    public abstract Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string database,
        string table,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets sample data for a specific column (unique non null values).
    /// </summary>
    public abstract Task<IReadOnlyList<string>> GetSampleDataAsync(
        string database,
        string table,
        string columnName,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets sample data for a table in csv format (first value is the cvs head line)
    /// </summary>
    /// <param name="database"></param>
    /// <param name="table"></param>
    /// <param name="limit"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public abstract Task<IReadOnlyList<string>> GetSampleInCsvFormatAsync(
        string database,
        string table,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch retrieves column information for all tables (optional optimization method).
    /// Subclasses can override this method to provide more efficient batch query implementations.
    /// </summary>
    /// <param name="database">Database name</param>
    /// <param name="tables">List of table names</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Dictionary of column information grouped by table name</returns>
    public virtual async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsForAllTablesAsync(
        string database,
        IReadOnlyList<string> tables,
        CancellationToken cancellationToken = default)
    {
        // Default implementation: parallel call to single table queries
        var tasks = tables.Select(async tableName =>
        {
            var columns = await GetColumnsAsync(database, tableName, cancellationToken);
            return new { TableName = tableName, Columns = columns };
        });

        var results = await Task.WhenAll(tasks);

        return results.ToDictionary(
            r => r.TableName,
            r => r.Columns);
    }

    /// <summary>
    /// Gets foreign key information for some tables in the specified database (optional optimization method).
    /// </summary>
    /// <param name="database">The name of the database.</param>
    /// <param name="tables">A list of table names.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A read-only dictionary mapping table names to their foreign key information.</returns>
    public virtual async Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> GetForeignKeysForAllTablesAsync(
        string database,
        IReadOnlyList<string> tables,
        CancellationToken cancellationToken = default)
    {
        // Default implementation: parallel call to single table queries
        var tasks = tables.Select(async tableName =>
        {
            var foreignKeys = await GetForeignKeysAsync(database, tableName, cancellationToken);
            return new { TableName = tableName, ForeignKeys = foreignKeys };
        });

        var results = await Task.WhenAll(tasks);

        return results.ToDictionary(
            r => r.TableName,
            r => r.ForeignKeys);
    }

    /// <summary>
    /// Batch retrieves sample data for all columns in multiple tables (optional optimization method).
    /// Subclasses can override this method to provide more efficient batch query implementations.
    /// </summary>
    /// <param name="database">Database name</param>
    /// <param name="tableColumns">Dictionary mapping table names to column names</param>
    /// <param name="limit">Number of examples to retrieve per column</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Nested Dictionary: Dictionary&lt;tableName, Dictionary&lt;columnName, examples[]&gt;&gt;</returns>
    public virtual async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>> GetSampleDataBatchAsync(
        string database,
        IReadOnlyDictionary<string, IReadOnlyList<string>> tableColumns,
        int limit = 3,
        CancellationToken cancellationToken = default)
    {
        // Default implementation: parallel call to single column queries
        var result = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>();

        await Task.WhenAll(tableColumns.Select(async kvp =>
        {
            var tableName = kvp.Key;
            var columns = kvp.Value;
            var tableMap = new Dictionary<string, IReadOnlyList<string>>();

            await Task.WhenAll(columns.Select(async columnName =>
            {
                try
                {
                    var examples = await GetSampleDataAsync(database, tableName, columnName, limit, cancellationToken);
                    lock (tableMap)
                    {
                        tableMap[columnName] = examples;
                    }
                }
                catch
                {
                    lock (tableMap)
                    {
                        tableMap[columnName] = Array.Empty<string>();
                    }
                }
            }));

            lock (result)
            {
                result[tableName] = tableMap;
            }
        }));

        return result;
    }

    /// <summary>
    /// Builds complete database information (batch parallel retrieval, optimized performance).
    /// </summary>
    public async Task<DatabaseInfo> GetDatabaseInfoAsync(
        string databaseName,
        CancellationToken cancellationToken = default)
    {
        var tables = await GetTablesAsync(databaseName, cancellationToken);

        // Batch retrieve column information for all tables
        var columnsByTable = await GetColumnsForAllTablesAsync(databaseName, tables, cancellationToken);

        // Batch retrieve foreign key information for all tables
        var foreignKeysByTable = await GetForeignKeysForAllTablesAsync(databaseName, tables, cancellationToken);

        // Prepare parameters for batch retrieving sample data
        var tableColumns = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var kvp in columnsByTable)
        {
            var tableName = kvp.Key;
            var columns = kvp.Value;

            // Filter columns for sample data according to configuration
            var filteredColumns = FilterColumnsForSampleData(columns);
            tableColumns[tableName] = filteredColumns.Select(col => col.Name).ToList();
        }

        // Use configured limit, default to 3
        var limit = _config.SampleData?.Limit ?? 3;

        // Batch retrieve all sample data
        var sampleDataByTable = await GetSampleDataBatchAsync(databaseName, tableColumns, limit, cancellationToken);

        // Assemble final result
        var tableInfos = tables.Select(tableName =>
        {
            var columns = columnsByTable.TryGetValue(tableName, out var cols) ? cols : Array.Empty<ColumnInfo>();
            var sampleData = sampleDataByTable.TryGetValue(tableName, out var sd) ? sd : new Dictionary<string, IReadOnlyList<string>>();

            // Populate sample data
            var columnsWithExamples = columns.Select(column =>
            {
                var examples = sampleData.TryGetValue(column.Name, out var ex) ? ex : Array.Empty<string>();
                return column with { Examples = examples };
            }).ToList();

            return new TableInfo
            {
                Name = tableName,
                Columns = columnsWithExamples,
                ForeignKeys = foreignKeysByTable.TryGetValue(tableName, out var fks) ? fks : Array.Empty<ForeignKeyInfo>()
            };
        }).ToList();

        return new DatabaseInfo
        {
            Id = $"{_config.Type}_{databaseName}",
            Name = databaseName,
            Tables = tableInfos,
            Schema = databaseName
        };
    }

    /// <summary>
    /// Ensure we have only valid columns from the list of column names to filter. 
    /// This is useful when the user provides a list of column names, 
    /// and we want to ensure that only existing columns are returned.
    /// </summary>
    /// <param name="database"></param>
    /// <param name="table"></param>
    /// <param name="columnNamesToFilter"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public virtual async Task<IReadOnlyList<string>> FilterColumns(string database,
        string table,
        IReadOnlyList<string> columnNamesToFilter,
        CancellationToken cancellationToken = default)
    {
        List<string> filteredColumnNames = new List<string>();

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);
            if (columns == null || columns.Count == 0)
            {
                return Array.Empty<string>();
            }

            foreach (var columnName in columnNamesToFilter)
            {
                var column = columns.FirstOrDefault(ci => ci.Name == columnName);
                if (column != null)
                {
                    filteredColumnNames.Add(column.Name);
                }
            }

            return filteredColumnNames;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to filter columns for {database}.{table}: {ex.Message}");
            return new List<string>(); ;
        }
    }

    /// <summary>
    /// Filters columns for sample data according to configuration.
    /// </summary>
    /// <param name="columns">All column information</param>
    /// <returns>Filtered column information</returns>
    protected IReadOnlyList<ColumnInfo> FilterColumnsForSampleData(IReadOnlyList<ColumnInfo> columns)
    {
        var excludeBinary = _config.SampleData?.ExcludeBinaryData ?? true;
        var excludeText = _config.SampleData?.ExcludeTextData ?? false;

        return columns.Where(column =>
        {
            var typeUpper = column.Type.ToUpperInvariant();

            // Is it a binary type?
            var isBinary = IsBinaryType(typeUpper);
            if (excludeBinary && isBinary)
            {
                return false;
            }

            // Is it a text type?
            var isText = IsTextType(typeUpper);
            if (excludeText && isText)
            {
                return false;
            }

            return true;
        }).ToList();
    }

    /// <summary>
    /// Determines if the type is a binary type.
    /// </summary>
    protected virtual bool IsBinaryType(string type)
    {
        string[] binaryTypes =
        [
            "BINARY", "VARBINARY", "BLOB", "TINYBLOB", "MEDIUMBLOB", "LONGBLOB",
            "BYTEA", "RAW", "LONG RAW"
        ];
        return binaryTypes.Any(t => type.ToUpper().Contains(t, StringComparison.Ordinal));
    }

    /// <summary>
    /// Determines if the type is a text type.
    /// </summary>
    protected virtual bool IsTextType(string type)
    {
        string[] textTypes =
        [
            "TEXT", "TINYTEXT", "MEDIUMTEXT", "LONGTEXT",
            "CLOB", "NCLOB"
        ];
        return textTypes.Any(t => type.ToUpper().Contains(t, StringComparison.Ordinal));
    }

    public string AlwaysEscapeCsv(string? value)
    {
        string escapted = "\"" + (value ?? "null").Replace("\"", "\"\"") + "\"";
        return escapted;
    }

    public string EscapeCsv(string? value)
    {
        if (value == null)
            return "null";

        if (string.IsNullOrWhiteSpace(value))
            return "\"\"";

        if (value.Contains(',') ||
            value.Contains('"') ||
            value.Contains('\r') ||
            value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
