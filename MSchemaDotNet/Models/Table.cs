using MSchemaDotNet.Types;
using System.Text;

namespace MSchemaDotNet.Models;

/// <summary>
/// Represents a database table with its metadata and provides formatting capabilities.
/// </summary>
public sealed class Table
{
    private readonly TableInfo _tableInfo;

    public Table(TableInfo tableInfo)
    {
        _tableInfo = tableInfo ?? throw new ArgumentNullException(nameof(tableInfo));
    }

    /// <summary>
    /// Gets the name of the table.
    /// </summary>
    public string Name => _tableInfo.Name;

    /// <summary>
    /// Gets all columns of the table.
    /// </summary>
    public IReadOnlyList<ColumnInfo> Columns => _tableInfo.Columns;

    /// <summary>
    /// Gets a specific column by name.
    /// </summary>
    /// <param name="columnName">The name of the column to find.</param>
    /// <returns>The column info if found; otherwise, null.</returns>
    public ColumnInfo? GetColumn(string columnName)
    {
        return _tableInfo.Columns.FirstOrDefault(col => 
            col.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
    }


    /// <summary>
    /// Get all foreign keys of the table.
    /// </summary>
    /// <returns></returns>
    public IReadOnlyList<ForeignKeyInfo> ForeignKeys => _tableInfo.ForeignKeys;

    /// <summary>
    /// Gets a specific foreign key by name.
    /// </summary>
    /// <param name="foreignKeyName">The name of the foreign key to find.</param>
    /// <returns>The foreign key info if found; otherwise, null.</returns>
    public ForeignKeyInfo? GetForeignKey(string foreignKeyName)
    {
        return _tableInfo.ForeignKeys.FirstOrDefault(fk =>
            fk.ForeignKeyName.Equals(foreignKeyName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Formats the table information as a string following a specific format (https://github.com/XGenerationLab/M-Schema).
    /// Format: 
    /// # Table: {tableName} 
    /// [
    /// (columnName: columnType, [Primary Key, ] [desc, ] Examples: [a1, a2 ,a3]),
    /// (columnName: columnType, [Primary Key, ] [desc, ] Examples: [a1, a2 ,a3])
    /// ]
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();

        var columns = _tableInfo.Columns.Select(col =>
        {
            return new Column(col);
        }).ToList();

        sb.AppendLine($"# Table: {_tableInfo.Name}");

        if (columns is not null && columns.Count > 0)
        {
            sb.AppendLine($"[");

            int index = 0;
            int count = columns.Count;

            foreach (var column in columns)
            {
                bool isLast = (index == count - 1);
                
                if (!isLast)
                {
                    sb.AppendLine($"{column.ToString()},");
                }
                else
                {
                    sb.AppendLine($"{column.ToString()}");
                }

                index++;
            }

            sb.AppendLine($"]");
        }

        // Remove the last newline
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Returns the underlying TableInfo for JSON serialization.
    /// </summary>
    public TableInfo ToJSON() => _tableInfo;
}
