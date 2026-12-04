using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MSchemaDotNet;
using MSchemaDotNet.Types;
using MSchemaDotNet.Models;

namespace MSchemaDotNet.Tool
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            using IHost host = Host.CreateDefaultBuilder(args)
                .UseContentRoot(AppContext.BaseDirectory)
                .ConfigureServices((context, services) =>
                {
                    DatabaseConfig databaseConfig = context.Configuration
                        .GetSection("DatabaseConfig")
                        .Get<DatabaseConfig>()
                        ?? throw new InvalidOperationException("Missing 'DatabaseConfig' section in appsettings.json.");
                    services.AddSingleton(databaseConfig);

                    MSchemaGenerationLightOptions generationOptions = MSchemaGenerationLightOptions.LoadGenerationOptions();

                    // To generate all the tables and columns, set TablesAndTheirColumnsForMSchema to null
                    //generationOptions = new MSchemaGenerationLightOptions
                    //{
                    //    TablesAndTheirColumnsForMSchema = null
                    //};

                    services.AddSingleton(generationOptions);

                    services.AddTransient<IMSchemaGeneratorLight, MSchemaGeneratorLight>();
                })
                .Build();

            IMSchemaGeneratorLight generator = host.Services.GetRequiredService<IMSchemaGeneratorLight>();

            string? question = "Your question here";
            string? evidence = "Your evidence here";
            (string? dbSchema, string? prompt) = await generator.GetSchemaAndPrompt(question, evidence);

            if (dbSchema is not null)
            {
                Console.WriteLine(dbSchema);
            }
            if (prompt is not null)
            {
                Console.WriteLine(prompt);
            }
        }
    }
}
