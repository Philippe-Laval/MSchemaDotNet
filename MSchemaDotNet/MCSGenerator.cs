using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using MySqlX.XDevAPI.Relational;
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

    }
}
