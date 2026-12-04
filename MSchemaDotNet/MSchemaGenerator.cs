using Microsoft.Extensions.Logging;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using MySqlX.XDevAPI;
using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet
{
    public interface IMSchemaGeneratorLight
    {
        Task<MSchema?> GetMSchema();
        Task<(string? dbSchema, string? prompt)> GetSchemaAndPrompt(string question, string? evidence = null);
        Task<string?> GetPrompt(string question, string? evidence = null);
    }

    public class MSchemaGeneratorLight : IMSchemaGeneratorLight
    {
        private readonly ILogger<MSchemaGeneratorLight> _logger;

        public DatabaseConfig Config { get; set; }
        public MSchemaGenerationLightOptions Options { get; set; }

        public MSchemaGeneratorLight(
            DatabaseConfig config,
            MSchemaGenerationLightOptions options,
            ILogger<MSchemaGeneratorLight> logger)
        {
            _logger = logger;
            Options = options;
            Config = config;
        }

        /// <summary>
        /// Generates the database M-Schema and optionally creates a prompt from the provided question and evidence.
        /// </summary>
        /// <remarks>Always disconnects from the database before returning.</remarks>
        /// <param name="question">Natural language question used to create a prompt. If null or whitespace, no prompt is created.</param>
        /// <param name="evidence">Additional context used when creating the prompt.</param>
        /// <returns>A tuple containing the generated database schema and the generated prompt, or null when no question is
        /// provided; returns empty strings if generation fails.</returns>
        public async Task<MSchema?> GetMSchema()
        {
            // Create connector using factory
            var connector = ConnectorFactory.CreateConnector(Config);

            try
            {
                await connector.ConnectAsync();
                _logger.LogInformation("Connected to database {DatabaseName}", Config.DatabaseName);

                var dbInfo = await connector.GetDatabaseInfoAsync(Config.DatabaseName ?? "main");

                // Create DatabaseName model
                var database = new Database(dbInfo);
                var mSchema = new MSchema(dbInfo, Options.TablesAndTheirColumnsForMSchema);

                return mSchema;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate M-Schema for {DatabaseName}", Config.DatabaseName);
                return null;
            }
            finally
            {
                await connector.DisconnectAsync();
                _logger.LogInformation("Disconnected from database {DatabaseName}", Config.DatabaseName);
            }
        }

        /// <summary>
        /// Generates the database M-Schema and optionally creates a prompt from the provided question and evidence.
        /// </summary>
        /// <remarks>Always disconnects from the database before returning.</remarks>
        /// <param name="question">Natural language question used to create a prompt. If null or whitespace, no prompt is created.</param>
        /// <param name="evidence">Additional context used when creating the prompt.</param>
        /// <returns>A tuple containing the generated database schema and the generated prompt, or null when no question is
        /// provided; returns empty strings if generation fails.</returns>
        public async Task<(string? dbSchema, string? prompt)> GetSchemaAndPrompt(string question, string? evidence = null)
        {
            string? dbSchema = null;
            string? prompt = null;

            MSchema? mSchema = await GetMSchema();
            if (mSchema is not null)
            {
                dbSchema = mSchema.ToString();
                prompt = mSchema.CreatePrompt(Config.Type.ToString(), dbSchema, question, evidence);
            }

            return (dbSchema, prompt);
        }

        public async Task<string?> GetPrompt(string question, string? evidence = null)
        {
            string? prompt = null;

            MSchema? mSchema = await GetMSchema();
            if (mSchema is not null)
            {
                string dbSchema = mSchema.ToString();
                string dialect = Config.Type.ToString();
                prompt = mSchema.CreatePrompt(dialect, dbSchema, question, evidence);
            }

            return prompt;
        }

    }
}
