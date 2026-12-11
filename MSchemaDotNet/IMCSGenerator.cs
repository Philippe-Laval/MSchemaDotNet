using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

namespace MSchemaDotNet
{
    public interface IMCSGenerator
    {
        DatabaseConfig Config { get; set; }

        Task<string> GetPromptForTableLinking(string databaseType, string? schema, string question, List<string> knowledgeEvidences);

        Task<string> GetPromptForColumnLinking(string databaseType, IReadOnlyList<string> tablesFilter, string question, List<string> knowledgeEvidences);

        Task<string> GetPromptForQuestionMasking(string databaseType, string question, List<string> knowledgeEvidences);

        Task<string> GetPromptForSQLGeneration(string databaseType, IReadOnlyList<string> tablesFilter,
            string question, List<string> knowledgeEvidences,
            List<Example> examples);

        Task<string> GetPromptforSQLSelection(string databaseType,
            IReadOnlyList<string> tablesFilter,
            string question, List<string> knowledgeEvidences,
            List<Example> examples,
            List<string> candidateSQLs);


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