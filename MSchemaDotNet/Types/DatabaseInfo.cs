namespace MSchemaDotNet.Types;

/// <summary>
/// DatabaseName information
/// </summary>
public sealed record DatabaseInfo
{
    /// <summary>
    /// Unique identifier of the database
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Name of the database
    /// </summary>
    public required string Name { get; init; }
    
    /// <summary>
    /// Schema of the database
    /// </summary>
    public string? Schema { get; init; }
    
    /// <summary>
    /// List of tables in the database
    /// </summary>
    public required IReadOnlyList<TableInfo> Tables { get; init; }
}