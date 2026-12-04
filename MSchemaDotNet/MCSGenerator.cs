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

        public async Task<string?> GetTables()
        {
            // Create connector using factory
            var connector = ConnectorFactory.CreateConnector(Config);

            try
            {
                await connector.ConnectAsync();
                _logger.LogInformation("Connected to database {DatabaseName}", Config.DatabaseName);

                DatabaseInfo dbInfo = await connector.GetDatabaseInfoAsync(Config.DatabaseName ?? "main");

                // Create DatabaseName model
                var database = new Database(dbInfo);


                return "";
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
