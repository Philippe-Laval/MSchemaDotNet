namespace MSchemaDotNet.Types;

using System.Text.Json.Serialization;

/// <summary>
/// Supported database types
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DatabaseType>))]
public enum DatabaseType
{
    [JsonStringEnumMemberName("mySql")]
    MySql,

    [JsonStringEnumMemberName("postgreSql")]
    PostgreSql,

    [JsonStringEnumMemberName("sqlite")]
    Sqlite,

    [JsonStringEnumMemberName("sqlServer")]
    SqlServer,

    [JsonStringEnumMemberName("oracle")]
    Oracle,

    [JsonStringEnumMemberName("oceanBaseOracle")]
    OceanBaseOracle
}
