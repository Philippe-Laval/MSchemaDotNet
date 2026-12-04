using MSchemaDotNet.Types;
using System.Text;
using System.Text.Json;

namespace MSchemaDotNet.Models;

/// <summary>
/// Represents a database with its metadata and tables.
/// </summary>
public sealed class Database
{
    private readonly DatabaseInfo _databaseInfo;
    private readonly Dictionary<string, Table> _tables;

    public Database(DatabaseInfo databaseInfo)
    {
        _databaseInfo = databaseInfo ?? throw new ArgumentNullException(nameof(databaseInfo));
        _tables = new Dictionary<string, Table>();

        // Initialize all tables
        foreach (var tableInfo in databaseInfo.Tables)
        {
            _tables[tableInfo.Name] = new Table(tableInfo);
        }
    }

    /// <summary>
    /// Gets the database ID.
    /// </summary>
    public string Id => _databaseInfo.Id;

    /// <summary>
    /// Gets the database name.
    /// </summary>
    public string Name => _databaseInfo.Name;

    /// <summary>
    /// Gets the database schema, if available.
    /// </summary>
    public string? Schema => _databaseInfo.Schema;

    /// <summary>
    /// Gets the names of all tables in the database.
    /// </summary>
    public IReadOnlyList<string> GetTableNames() => _tables.Keys.ToList();

    /// <summary>
    /// Gets a specific table by name.
    /// </summary>
    /// <param name="tableName">The name of the table to find.</param>
    /// <returns>The table if found; otherwise, null.</returns>
    public Table? GetTable(string tableName)
    {
        return _tables.TryGetValue(tableName, out var table) ? table : null;
    }

    /// <summary>
    /// Gets all tables in the database.
    /// </summary>
    public IReadOnlyList<Table> Tables => _tables.Values.ToList();

    /// <summary>
    /// Formats the database information as a string following a specific format (https://github.com/XGenerationLab/M-Schema).
    /// Format: 
    /// [DB_ID] {dbname} 
    /// [Schema]
    /// #Table: {tableName} [(columnName: columnType, [Primary Key, ] [desc,] Examples: [a1, a2 ,a3])]
    /// [Foreign keys]
    /// table1.column1=table2.column2
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();

        // Add database ID and name
        sb.AppendLine($"[DB_ID] {_databaseInfo.Name}");

        // Add Schema
        sb.AppendLine("[Schema]");

        // Add all tables
        foreach (var table in _tables.Values)
        {
            sb.AppendLine(table.ToString());
        }

        // Add Schema
        sb.AppendLine("[Foreign keys]");

        foreach(var table in _tables.Values)
        { 
            foreach (var fk in table.ForeignKeys)
            {
                foreach(var c in fk.Columns)
                {
                    sb.AppendLine($"{fk.SourceTable}.{c.SourceColumn}={fk.TargetTable}.{c.TargetColumn}");
                    //sb.AppendLine($"{fk.SourceSchema}.{fk.SourceTable}.{c.SourceColumn}={fk.TargetSchema}.{fk.TargetTable}.{c.TargetColumn}");
                }
            }
        }

        // Remove the last newline
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Returns the underlying DatabaseInfo for JSON serialization.
    /// </summary>
    public DatabaseInfo ToJson() => _databaseInfo;

    /// <summary>
    /// Serialize to JSON
    /// </summary>
    /// <param name="option"></param>
    /// <returns></returns>
    public string SerializeToJson(JsonSerializerOptions? option = null)
    {
        var options = option ?? new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var json = JsonSerializer.Serialize(_databaseInfo, options);
        return json;
    }

    public static Database DeserializeFromJson(string json, JsonSerializerOptions? option = null)
    {
        var options = option ?? new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        var databaseInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
        if (databaseInfo == null)
        {
            throw new InvalidOperationException("Failed to deserialize JSON to DatabaseInfo.");
        }
        return new Database(databaseInfo);
    }
}
