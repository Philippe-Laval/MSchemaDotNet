namespace MSchemaDotNet.Types;

/// <summary>
/// DatabaseName configuration
/// </summary>
public sealed record DatabaseConfig
{
    public required string Host { get; init; }

    public int? Port { get; init; }

    public required DatabaseType Type { get; init; }

    public string? User { get; init; }

    public string? Password { get; init; }

    /// <summary>
    /// Name of the database
    /// </summary>
    public string? DatabaseName { get; init; }

    /// <summary>
    /// Path to the database file (used for sqlite)
    /// </summary>
    public string? DatabasePath { get; init; }

    /// <summary>
    /// Sample data configuration.
    /// </summary>
    public SampleDataConfig? SampleData { get; init; }
}
