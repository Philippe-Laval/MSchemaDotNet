using MSchemaDotNet.Types;

namespace MSchemaDotNet
{
    public interface IMCSGenerator
    {
        DatabaseConfig Config { get; set; }

        Task<string?> GetTableDescriptions(
            bool includeColumnTypes = false,
            bool includeForeignKeys = true,
            IReadOnlyList<string>? tablesFilter = null);

        Task<string?> GetColumnTypeAndDescriptions(
            IReadOnlyList<string>? tablesFilter = null);

        Task<string?> GetSampleRowsInCsvFormat(
            IReadOnlyList<string>? tablesFilter = null);
    }
}