using Microsoft.Extensions.Logging;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet.Tests
{
    [TestClass]
    public class MSchemaGeneratorLightTest
    {
        public TestContext TestContext { get; set; } = null!;

        private const string DatabaseDirectory = @"C:\CodeGithubPerso\BenchmarkSpider\BenchmarkSpider.Library\spider\database";

        [TestMethod]
        public async Task TestGetPrompt()
        {
            string databaseName = "academic";
            string databasePath = System.IO.Path.Combine(DatabaseDirectory, databaseName, $"{databaseName}.sqlite");

            var config = new DatabaseConfig
            {
                Host = "localhost",
                Type = DatabaseType.Sqlite,
                DatabaseName = databaseName,
                DatabasePath = databasePath,
                SampleData = new SampleDataConfig
                {
                    Limit = 5,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            };

            using var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Debug);
                builder.AddProvider(new TestContextLoggerProvider(TestContext));
            });
            ILogger<MSchemaGeneratorLight> logger = loggerFactory.CreateLogger<MSchemaGeneratorLight>();

            MSchemaGenerationLightOptions options = new MSchemaGenerationLightOptions();
            MSchemaGeneratorLight mSchemaGenerator = new MSchemaGeneratorLight(config, options, logger);
            string? prompt = await mSchemaGenerator.GetPrompt("question", "evidence");
            Assert.IsNotNull(prompt);
        }
    }
}
