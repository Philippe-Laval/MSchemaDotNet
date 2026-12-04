using Microsoft.Extensions.Logging;
using MSchemaDotNet.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace MSchemaDotNet.Tests
{
    [TestClass]
    public sealed class MCSGeneratorTest
    {
        public TestContext TestContext { get; set; } = null!;

        private const string DatabaseDirectory = @"C:\CodeGithubPerso\BenchmarkSpider\BenchmarkSpider.Library\spider\database";



        [TestMethod]
        public async Task TestCompleteWorkflow_GetDatabaseInfo()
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
            ILogger<MCSGenerator> logger = loggerFactory.CreateLogger<MCSGenerator>();

            MCSGenerator mcsGenerator = new MCSGenerator(config, logger);
            string? tables = await mcsGenerator.GetTables();
            Assert.IsNotNull(tables);

        }
    }
}
