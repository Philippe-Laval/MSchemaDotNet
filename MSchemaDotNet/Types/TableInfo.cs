namespace MSchemaDotNet.Types;

/// <summary>
/// Table information
/// </summary>
public sealed record TableInfo
{
    /// <summary>
    /// Name of the table
    /// </summary>
    public required string Name { get; init; }
    /// <summary>
    /// Description of the table
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// List of columns in the table
    /// </summary>
    public required IReadOnlyList<ColumnInfo> Columns { get; init; }
    /// <summary>
    /// List of foreign keys in the table
    /// </summary>
    public required IReadOnlyList<ForeignKeyInfo> ForeignKeys { get; init; }
}
