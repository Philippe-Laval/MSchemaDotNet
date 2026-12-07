using Microsoft.Data.Sqlite;
using MSchemaDotNet.Types;
using System.Text.RegularExpressions;

// https://github.com/sqlalchemy/sqlalchemy/blob/main/lib/sqlalchemy/dialects/sqlite/base.py

namespace MSchemaDotNet.Connectors;

/// <summary>
/// SQLite database connector using Microsoft.Data.Sqlite.
/// </summary>
public sealed class SqliteConnector : BaseConnector
{
    private SqliteConnection? _connection;

    public SqliteConnector(DatabaseConfig config) : base(config)
    {
    }

    public override async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_config.DatabasePath))
        {
            throw new InvalidOperationException("SQLite requires database path in config.DatabasePath");
        }

        var connectionString = new SqliteConnectionStringBuilder
        {      
            DataSource = _config.DatabasePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        _connection = new SqliteConnection(connectionString);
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

    public override Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default)
    {
        // SQLite has only one database file, return the database name
        IReadOnlyList<string> databases = new[] { _config.DatabaseName ?? "main" };
        return Task.FromResult(databases);
    }

    public override async Task<IReadOnlyList<string>> GetTablesAsync(
        string database,
        CancellationToken cancellationToken = default)
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Not connected to database");
        }

        // sqlite_master returns: type, name, tbl_name, rootpage, sql

        const string sql = """
            SELECT name 
            FROM sqlite_master 
            WHERE type = 'table' 
              AND name NOT LIKE 'sqlite_%'
            ORDER BY name
            """;

        await using var command = _connection.CreateCommand();
        command.CommandText = sql;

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

        // Use PRAGMA table_info to get column information
        await using var command = _connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({QuoteIdentifier(table)})";

        var columns = new List<ColumnInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            // PRAGMA table_info returns: cid, name, type, notnull, dflt_value, pk
            var name = reader.GetString(1); // name
            var type = reader.GetString(2); // type
            var notNull = reader.GetInt32(3); // notnull
            var defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4); // dflt_value
            var pk = reader.GetInt32(5); // pk

            columns.Add(new ColumnInfo
            {
                Name = name,
                Type = type,
                IsPrimaryKey = pk == 1,
                Nullable = (notNull == 0),
                DefaultValue = defaultValue,
                Examples = Array.Empty<string>()
            });
        }

        return columns;
    }

    /// <summary>
    /// Récupère un ensemble de valeurs d’exemple distinctes et non nulles à partir d’une colonne de table.
    /// </summary>
    /// <remarks>La méthode filtre les valeurs nulles et la chaîne littérale "null". Si la colonne n’existe
    /// pas, si la table ne contient pas de colonnes exploitables, ou si une erreur survient, une liste vide est
    /// retournée. Lorsque <paramref name="limit"/> est <see langword="null"/>, une limite de 3 est utilisée.</remarks>
    /// <param name="database">Nom de la base de données contenant la table cible.</param>
    /// <param name="table">Nom de la table à interroger.</param>
    /// <param name="columnName">Nom de la colonne à échantillonner.</param>
    /// <param name="limit">Nombre maximal de valeurs à retourner. Utilise la valeur par défaut si non spécifié.</param>
    /// <param name="cancellationToken">Jeton utilisé pour propager une demande d’annulation de l’opération asynchrone.</param>
    /// <returns>Une liste en lecture seule de valeurs de colonne converties en chaîne. Retourne une liste vide si aucune valeur
    /// valide n’est disponible ou en cas d’échec.</returns>
    /// <exception cref="InvalidOperationException">Levée lorsque la connexion à la base de données n’est pas initialisée.</exception>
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
            #region Check that the column exists in the table
            IReadOnlyList<ColumnInfo> columns = await  GetColumnsAsync(database, table, cancellationToken);
            if (columns == null || columns.Count == 0)
            {
                return Array.Empty<string>();
            }

            var column = columns.FirstOrDefault(ci => ci.Name == columnName);
            if (column == null)
            {
                Console.WriteLine($"Warning: Column '{columnName}' does not exist in table '{table}'");
                return Array.Empty<string>();
            }
            #endregion

            await using var command = _connection.CreateCommand();
            command.CommandText = $"""
                SELECT DISTINCT {QuoteIdentifier(columnName)}
                FROM {QuoteIdentifier(table)}
                WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                LIMIT @limit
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

        // SQLite requires individual PRAGMA calls for each table
        // Execute them sequentially (PRAGMA is fast in SQLite)
        foreach (var tableName in tables)
        {
            try
            {
                await using var command = _connection.CreateCommand();
                command.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)})";

                var columns = new List<ColumnInfo>();
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);

                // PRAGMA table_info returns: cid, name, type, notnull, dflt_value, pk
                while (await reader.ReadAsync(cancellationToken))
                {
                    var name = reader.GetString(1);
                    var type = reader.GetString(2);
                    var notNull = reader.GetInt32(3);
                    var defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4);
                    var pk = reader.GetInt32(5);

                    columns.Add(new ColumnInfo
                    {
                        Name = name,
                        Type = type,
                        IsPrimaryKey = pk == 1,
                        Nullable = notNull == 0,
                        DefaultValue = defaultValue,
                        Examples = Array.Empty<string>()
                    });
                }

                columnsByTable[tableName] = columns;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: Failed to get columns for table {tableName}: {ex.Message}");
                columnsByTable[tableName] = Array.Empty<ColumnInfo>();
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
                        FROM {QuoteIdentifier(tableName)}
                        WHERE {QuoteIdentifier(columnName)} IS NOT NULL
                        LIMIT @limit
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

            result[tableName] = tableMap;
        }

        return result;
    }

    /// <summary>
    /// Quotes an identifier for safe use in SQL (prevents SQL injection).
    /// </summary>
    /// <param name="identifier">The identifier to quote.</param>
    /// <returns></returns>
    private static string QuoteIdentifier(string identifier)
    {
        // SQLite uses double quotes for identifiers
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
    /// <param name="database">Nom de la base de données.</param>
    /// <param name="table">Nom de la table, éventuellement qualifié par le schéma.</param>
    /// <param name="cancellationToken">Jeton d'annulation pour annuler l'opération asynchrone.</param>
    /// <returns>Liste en lecture seule contenant les informations sur les clés étrangères de la table, ou une liste vide si une
    /// erreur se produit.</returns>
    /// <exception cref="InvalidOperationException">Levée lorsque la connexion à la base de données n'est pas établie.</exception>
    public override async Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, string table, CancellationToken cancellationToken = default)
    {
        string foreignKeysQuery = $"PRAGMA foreign_key_list({QuoteIdentifier(table)});";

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

            var idOrdinal = reader.GetOrdinal("id");
            var seqOrdinal = reader.GetOrdinal("seq");
            var tableOrdinal = reader.GetOrdinal("table");
            var fromOrdinal = reader.GetOrdinal("from");
            var toOrdinal = reader.GetOrdinal("to");
            var on_updateOrdinal = reader.GetOrdinal("on_update");
            var on_deleteOrdinal = reader.GetOrdinal("on_delete");
            var matchOrdinal = reader.GetOrdinal("match");

            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(
                    new ForeignKeyRow(
                        ForeignKeyName: reader.GetString(idOrdinal),
                        SourceSchema: "main",
                        SourceTable: table,
                        SourceColumn: reader.GetString(fromOrdinal),
                        TargetSchema: "main",
                        TargetTable: reader.GetString(tableOrdinal),
                        TargetColumn: reader.GetString(toOrdinal),
                        ColumnOrder: reader.GetInt32(seqOrdinal),
                        DeleteAction: reader.GetString(on_deleteOrdinal),
                        UpdateAction: reader.GetString(on_updateOrdinal),
                        IsDisabled: null,
                        IsNotTrusted: null,
                        Match: reader.IsDBNull(matchOrdinal) ? null : reader.GetString(matchOrdinal)));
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

/*
 private static async Task<List<SqliteForeignKey>> ReadForeignKeysAsync(
        SqliteConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA foreign_key_list({QuoteIdentifierLiteral(tableName)});";

        var foreignKeys = new List<SqliteForeignKey>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            foreignKeys.Add(new SqliteForeignKey(
                Id: reader.GetInt32(reader.GetOrdinal("id")),
                Sequence: reader.GetInt32(reader.GetOrdinal("seq")),
                ReferencedTable: reader.GetString(reader.GetOrdinal("table")),
                FromColumn: reader.GetString(reader.GetOrdinal("from")),
                ToColumn: reader.IsDBNull(reader.GetOrdinal("to"))
                    ? null
                    : reader.GetString(reader.GetOrdinal("to")),
                OnUpdate: reader.GetString(reader.GetOrdinal("on_update")),
                OnDelete: reader.GetString(reader.GetOrdinal("on_delete")),
                Match: reader.GetString(reader.GetOrdinal("match"))));
        }

        return foreignKeys;
    }
*/
