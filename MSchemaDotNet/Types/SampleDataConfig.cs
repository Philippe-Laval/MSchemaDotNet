namespace MSchemaDotNet.Types;

/// <summary>
/// Sample data configuration
/// </summary>
public sealed record SampleDataConfig
{
    /// <summary>
    /// Controls the size of sample data. Default is 3.
    /// </summary>
    public int Limit { get; init; } = 3;

    /// <summary>
    /// Whether binary data should be excluded. Default is true.
    /// </summary>
    public bool ExcludeBinaryData { get; init; } = true;

    /// <summary>
    /// Whether text data should be excluded. Default is false.
    /// </summary>
    public bool ExcludeTextData { get; init; } = false;
}
