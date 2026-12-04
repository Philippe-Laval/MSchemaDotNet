using System.Text.Json;

namespace MSchemaDotNet.Models
{
    public class MSchemaGenerationLightOptions
    {
        /// <summary>
        /// Indicates which tables and their columns to include in the generated M-Schema.
        /// If null, all tables and columns will be included.
        /// The dictionary keys are table names to be included in the M-Schema, 
        /// and the values are lists of column names for each table we want to be included in the M-Schema.
        /// </summary>
        public IReadOnlyDictionary<string, IReadOnlyList<string>>? TablesAndTheirColumnsForMSchema { get; init; } = null;

        public MSchemaGenerationLightOptions(IReadOnlyDictionary<string, IReadOnlyList<string>>? tablesAndTheirColumnsForMSchema = null)
        {
            // If TablesAndTheirColumnsForMSchema is null, all tables and columns will be included in the generated M-Schema
            TablesAndTheirColumnsForMSchema = tablesAndTheirColumnsForMSchema;
        }


        /// <summary>
        /// Load generation options in "appsettings.json".
        /// </summary>
        /// <returns>an MSchemaGenerationLightOptions object</returns>
        public static MSchemaGenerationLightOptions LoadGenerationOptions()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            return LoadGenerationOptions(path);
        }

        /// <summary>
        /// Load generation options.
        /// The configuration system drops empty JSON arrays, so "Employee": [] would silently disappear.
        /// Reading the JSON directly keeps tables with an empty column list.
        /// </summary>
        /// <param name="path">Path to the json file</param>
        /// <returns>an MSchemaGenerationLightOptions object</returns>
        public static MSchemaGenerationLightOptions LoadGenerationOptions(string path)
        {
            if (!File.Exists(path))
            {
                return new MSchemaGenerationLightOptions();
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path),
                new JsonDocumentOptions {
                    CommentHandling = JsonCommentHandling.Skip, 
                    AllowTrailingCommas = true 
                });

            if (!document.RootElement.TryGetProperty("MSchemaGenerationLightOptions", out JsonElement section)
                || !section.TryGetProperty("TablesAndTheirColumnsForMSchema", out JsonElement tables)
                || tables.ValueKind != JsonValueKind.Object)
            {
                return new MSchemaGenerationLightOptions();
            }

            var result = new Dictionary<string, IReadOnlyList<string>>();
            foreach (JsonProperty table in tables.EnumerateObject())
            {
                result[table.Name] = table.Value.ValueKind == JsonValueKind.Array
                    ? table.Value.EnumerateArray().Select(x => x.GetString()!).ToList()
                    : new List<string>();
            }

            return new MSchemaGenerationLightOptions { TablesAndTheirColumnsForMSchema = result };
        }
    }
}
