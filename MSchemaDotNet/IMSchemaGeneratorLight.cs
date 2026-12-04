using MSchemaDotNet.Models;

namespace MSchemaDotNet
{
    public interface IMSchemaGeneratorLight
    {
        Task<MSchema?> GetMSchema();
        Task<(string? dbSchema, string? prompt)> GetSchemaAndPrompt(string question, string? evidence = null);
        Task<string?> GetPrompt(string question, string? evidence = null);
    }
}
