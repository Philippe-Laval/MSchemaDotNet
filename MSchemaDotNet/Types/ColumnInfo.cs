using System.Text;
using static System.Runtime.InteropServices.Marshalling.IIUnknownCacheStrategy;

namespace MSchemaDotNet.Types;

/// <summary>
/// Column information
/// </summary>
public sealed record ColumnInfo
{
    /// <summary>
    /// Name of the column
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Type of the column
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Is the column the primary key
    /// </summary>
    public required bool IsPrimaryKey { get; init; }

    /// <summary>
    /// Description of the column
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Is the column nullable
    /// </summary>
    public bool? Nullable { get; init; }

    /// <summary>
    /// Default value of the column
    /// </summary>
    public string? DefaultValue { get; init; }

    /// <summary>
    /// Examples of values for the column
    /// </summary>
    public IReadOnlyList<string>? Examples { get; init; }   
}
