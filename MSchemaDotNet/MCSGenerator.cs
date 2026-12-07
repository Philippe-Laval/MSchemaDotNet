using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet
{
    public class MCSGenerator : IMCSGenerator
    {
        private readonly ILogger<MCSGenerator> _logger;

        public DatabaseConfig Config { get; set; }

        public MCSGenerator(DatabaseConfig config, ILogger<MCSGenerator> logger)
        {
            _logger = logger;
            Config = config;
        }

        public async Task<string> GetPromptForTableLinking(string databaseType, string question, List<string> knowledgeEvidences)
        {
            string? schema = await GetTableDescriptions(includeColumnTypes: false,
                includeForeignKeys: true,
                tablesFilter: null) ?? string.Empty;
            return SchemaLinkingPrompts.GetPromptForTableLinking(databaseType, schema, question, knowledgeEvidences);
        }

        public async Task<string> GetPromptForColumnLinking(string databaseType, IReadOnlyList<string> tablesFilter, string question, List<string> knowledgeEvidences)
        {
            string? schema = await GetTableDescriptions(includeColumnTypes: false, 
                includeForeignKeys: true, 
                tablesFilter: tablesFilter) ?? string.Empty;

            return SchemaLinkingPrompts.GetPromptForColumnLinking(databaseType, schema, question, knowledgeEvidences);
        }

        public async Task<string> GetPromptForQuestionMasking(string databaseType, string question, List<string> knowledgeEvidences)
        {
            string? schema = await GetTableDescriptions(includeColumnTypes: false,
                includeForeignKeys: true,
                tablesFilter: null) ?? string.Empty;
            return SchemaLinkingPrompts.GetPromptForQuestionMasking(databaseType, schema, question, knowledgeEvidences);
        }

        public async Task<string> GetPromptForSQLGeneration(string databaseType, IReadOnlyList<string> tablesFilter,
            string question, List<string> knowledgeEvidences,
            List<Example> examples)
        {
            string schema = await GetTableDescriptions(includeColumnTypes: false,
                includeForeignKeys: true,
                tablesFilter: tablesFilter) ?? string.Empty;
            string typeAndDescriptionForColumns = await GetColumnTypeAndDescriptions(tablesFilter) ?? string.Empty;
            string rowsInCsvFormat = await GetSampleRowsInCsvFormat(tablesFilter) ?? string.Empty;

            return SchemaLinkingPrompts.GetPromptForSQLGeneration(databaseType, schema, typeAndDescriptionForColumns, rowsInCsvFormat, question, knowledgeEvidences, examples);
        }

        public async Task<string> GetPromptforSQLSelection(string databaseType,
            IReadOnlyList<string> tablesFilter,
            string question, List<string> knowledgeEvidences,
            List<Example> examples,
            List<string> candidateSQLs)
        {
            string schema = await GetTableDescriptions(includeColumnTypes: false,
                includeForeignKeys: true,
                tablesFilter: tablesFilter) ?? string.Empty;
            string typeAndDescriptionForColumns = await GetColumnTypeAndDescriptions(tablesFilter) ?? string.Empty;
            string rowsInCsvFormat = await GetSampleRowsInCsvFormat(tablesFilter) ?? string.Empty;

            return SchemaLinkingPrompts.GetPromptforSQLSelection(databaseType, schema, typeAndDescriptionForColumns, rowsInCsvFormat, question, knowledgeEvidences, examples, candidateSQLs);
        }


        /// <summary>
        /// Get the description of the database table ("table_name(column_name)" and links between table)
        /// </summary>
        /// <param name="tablesFilter">Optional list of table thta servers as a filter in the output.</param>
        /// <param name="includeColumnTypes">Optional boolean to include column types in the output.</param>
        /// <param name="includeForeignKeys">Optional boolean to include foreign key relationships in the output.</param>
        /// <returns></returns>
        public async Task<string?> GetTableDescriptions(
            bool includeColumnTypes = false,
            bool includeForeignKeys = true,
            IReadOnlyList<string>? tablesFilter = null)
        {
            // Create connector using factory
            var connector = ConnectorFactory.CreateConnector(Config);

            try
            {
                await connector.ConnectAsync();
                _logger.LogInformation("Connected to database {DatabaseName}", Config.DatabaseName);

                DatabaseInfo dbInfo = await connector.GetDatabaseInfoAsync(Config.DatabaseName ?? "main");

                StringBuilder sb = new StringBuilder();

                foreach (var table in dbInfo.Tables)
                {
                    if (tablesFilter != null && !tablesFilter.Contains(table.Name))
                    {
                        _logger.LogInformation("Table {TableName} is filtered out", table.Name);
                        continue;
                    }
                    else
                    {
                        _logger.LogInformation("Table: {TableName}", table.Name);
                    }

                    string columnNames =
                        includeColumnTypes ? String.Join(",", table.Columns.Select(c => $"{c.Name}:{c.Type}"))
                        : String.Join(",", table.Columns.Select(c => $"{c.Name}"));

                    sb.AppendLine($"# {table.Name}({columnNames})");
                }

                if (includeForeignKeys)
                {
                    sb.AppendLine($"#");

                    foreach (var table in dbInfo.Tables)
                    {
                        if (tablesFilter != null && !tablesFilter.Contains(table.Name))
                        {
                            continue;
                        }

                        foreach (var fk in table.ForeignKeys)
                        {
                            foreach (var c in fk.Columns)
                            {
                                sb.AppendLine($"# {fk.SourceTable}.{c.SourceColumn}={fk.TargetTable}.{c.TargetColumn}");
                            }
                        }
                    }
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate tables for {DatabaseName}", Config.DatabaseName);
                return null;
            }
            finally
            {
                await connector.DisconnectAsync();
                _logger.LogInformation("Disconnected from database {DatabaseName}", Config.DatabaseName);
            }
        }


        public async Task<string?> GetColumnTypeAndDescriptions(IReadOnlyList<string>? tablesFilter = null)
        {
            // Create connector using factory
            var connector = ConnectorFactory.CreateConnector(Config);

            try
            {
                await connector.ConnectAsync();
                _logger.LogInformation("Connected to database {DatabaseName}", Config.DatabaseName);

                DatabaseInfo dbInfo = await connector.GetDatabaseInfoAsync(Config.DatabaseName ?? "main");

                StringBuilder sb = new StringBuilder();

                foreach (var table in dbInfo.Tables)
                {
                    if (tablesFilter != null && !tablesFilter.Contains(table.Name))
                    {
                        _logger.LogInformation("Table {TableName} is filtered out", table.Name);
                        continue;
                    }
                    else
                    {
                        _logger.LogInformation("Table: {TableName}", table.Name);
                    }

                    sb.AppendLine($"# [{table.Name}]");

                    foreach (var column in table.Columns)
                    {
                        sb.AppendLine($"- {column.Name} ({column.Type}) : {column.Description}");
                    }

                    sb.AppendLine("");
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate tables for {DatabaseName}", Config.DatabaseName);
                return null;
            }
            finally
            {
                await connector.DisconnectAsync();
                _logger.LogInformation("Disconnected from database {DatabaseName}", Config.DatabaseName);
            }
        }


        public async Task<string?> GetSampleRowsInCsvFormat(IReadOnlyList<string>? tablesFilter = null)
        {
            if (Config.SampleData is null || Config.SampleData.Limit <= 0)
            {
                _logger.LogInformation("Sample data limit is set to 0 or less, skipping sample data generation.");
                return null;
            }

            // Create connector using factory
            var connector = ConnectorFactory.CreateConnector(Config);

            try
            {
                await connector.ConnectAsync();
                _logger.LogInformation("Connected to database {DatabaseName}", Config.DatabaseName);

                DatabaseInfo dbInfo = await connector.GetDatabaseInfoAsync(Config.DatabaseName ?? "main");

                StringBuilder sb = new StringBuilder();

                foreach (var table in dbInfo.Tables)
                {
                    if (tablesFilter != null && !tablesFilter.Contains(table.Name))
                    {
                        _logger.LogInformation("Table {TableName} is filtered out", table.Name);
                        continue;
                    }
                    else
                    {
                        _logger.LogInformation("Table: {TableName}", table.Name);
                    }

                    int maxCount = 0;
                    foreach (var column in table.Columns)
                    {
                        int count = column.Examples is not null ? column.Examples.Count : 0;
                        if (count > maxCount)
                        {
                            maxCount = count;
                        }
                    }

                    if (maxCount == 0)
                    {
                        _logger.LogInformation("No sample data available for table {TableName}, skipping.", table.Name);
                        continue;
                    }

                    sb.AppendLine($"# [{table.Name}]");

                    string csvHeader = string.Join(",", table.Columns.Select(c => c.Name));
                    sb.AppendLine(csvHeader);

                    for (int i = 0; i < Math.Min(maxCount, Config.SampleData.Limit); i++)
                    {
                        List<string> rowValues = new List<string>();

                        foreach (var column in table.Columns)
                        {
                            string value;

                            if (column.Examples is null || i >= column.Examples.Count)
                            {
                                value = "";
                            }
                            else
                            {
                                value = column.Examples[i];
                            }

                            rowValues.Add(value);
                        }
                        
                        string csvRow = string.Join(",", rowValues);
                        sb.AppendLine(csvRow);
                    }
          
                    sb.AppendLine("");
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate tables for {DatabaseName}", Config.DatabaseName);
                return null;
            }
            finally
            {
                await connector.DisconnectAsync();
                _logger.LogInformation("Disconnected from database {DatabaseName}", Config.DatabaseName);
            }
        }

    }
}
