using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Text;
using static Mysqlx.Expect.Open.Types.Condition.Types;

namespace MSchemaDotNet.Models;

public sealed class Column
{
    private readonly ColumnInfo _columnInfo;

    public Column(ColumnInfo columnInfo)
    {
        _columnInfo = columnInfo ?? throw new ArgumentNullException(nameof(columnInfo));
    }

    /// <summary>
    /// Formats the column information as a string following a specific format (https://github.com/XGenerationLab/M-Schema).
    /// Format: 
    /// (columnName: columnType, [Primary Key, ] [desc, ] Examples: [a1, a2 ,a3])
    /// </summary>
    public override string ToString()
    {
        var columnStr = $"{_columnInfo.Name}: {_columnInfo.Type}";
        var attributes = new List<string>();

        if (_columnInfo.IsPrimaryKey)
        {
            attributes.Add("Primary Key");
        }

        if (!string.IsNullOrWhiteSpace(_columnInfo.Description))
        {
            attributes.Add(_columnInfo.Description);
        }

        if (_columnInfo.Examples is { Count: > 0 })
        {
            attributes.Add($"Examples: [{string.Join(", ", _columnInfo.Examples)}]");
        }

        if (attributes.Count > 0)
        {
            columnStr += $", {string.Join(", ", attributes)}";
        }

        return $"({columnStr})";
    }
}
