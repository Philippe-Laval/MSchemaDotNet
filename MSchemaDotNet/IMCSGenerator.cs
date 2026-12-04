using MSchemaDotNet.Types;

namespace MSchemaDotNet
{
    public interface IMCSGenerator
    {
        DatabaseConfig Config { get; set; }

        Task<string?> GetTables();
    }
}