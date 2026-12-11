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
        public async Task TestGetTableDescriptions_WithoutFilter()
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
            string? tables = await mcsGenerator.GetTableDescriptions(
                includeColumnTypes: false,
                includeForeignKeys: true);
            Assert.IsNotNull(tables);

            string expected =
"""
# author ( aid, homepage, name, oid )
# cite ( cited, citing )
# conference ( cid, homepage, name )
# domain ( did, name )
# domain_author ( aid, did )
# domain_conference ( cid, did )
# domain_journal ( did, jid )
# domain_keyword ( did, kid )
# domain_publication ( did, pid )
# journal ( homepage, jid, name )
# keyword ( keyword, kid )
# organization ( continent, homepage, name, oid )
# publication ( abstract, cid, citation_num, jid, pid, reference_num, title, year )
# publication_keyword ( pid, kid )
# writes ( aid, pid )
#
# cite.citing = publication.pid
# cite.cited = publication.pid
# domain_author.did = domain.did
# domain_author.aid = author.aid
# domain_conference.did = domain.did
# domain_conference.cid = conference.cid
# domain_journal.did = domain.did
# domain_journal.jid = journal.jid
# domain_keyword.did = domain.did
# domain_keyword.kid = keyword.kid
# domain_publication.did = domain.did
# domain_publication.pid = publication.pid
# publication.cid = conference.cid
# publication.jid = journal.jid
# publication_keyword.kid = keyword.kid
# publication_keyword.pid = publication.pid
# writes.aid = author.aid
# writes.pid = publication.pid
""";

            string[] lines = expected.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                Assert.Contains(line, tables, $"Expected line '{line}' not found in the output.");
            }
        }

        [TestMethod]
        public async Task TestGetTableDescriptions_WithFilter()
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

            List<string> tablesFilter = new List<string> { "author", "domain", "domain_author" };
            string? tables = await mcsGenerator.GetTableDescriptions(
                includeColumnTypes: false,
                includeForeignKeys: true,
                tablesFilter: tablesFilter);
            Assert.IsNotNull(tables);

            string expected =
"""
# author ( aid, homepage, name, oid )
# domain ( did, name )
# domain_author ( aid, did )
#
# domain_author.did = domain.did
# domain_author.aid = author.aid
""";
            string[] lines = expected.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                Assert.Contains(line, tables, $"Expected line '{line}' not found in the output.");
            }
        }

        [TestMethod]
        public async Task TestGetTableDescriptions_WithTypeWithoutForeignKeysWithFilter()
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

            List<string> tablesFilter = new List<string> { "author", "domain", "domain_author" };
            string? tables = await mcsGenerator.GetTableDescriptions(
                includeColumnTypes: true,
                includeForeignKeys: false,
                tablesFilter: tablesFilter);
            Assert.IsNotNull(tables);

            string expected =
"""
# author ( aid: INT, homepage: TEXT, name: TEXT, oid: INT )
# domain ( did: INT, name: TEXT )
# domain_author ( aid: INT, did: INT )
""";
            string[] lines = expected.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                Assert.Contains(line, tables, $"Expected line '{line}' not found in the output.");
            }

        }


        [TestMethod]
        public async Task TestGetColumnTypeAndDescriptions()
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
            List<string> tablesFilter = new List<string> { "author", "domain", "domain_author" };
            string? tables = await mcsGenerator.GetColumnTypeAndDescriptions(
                tablesFilter: tablesFilter);
            Assert.IsNotNull(tables);

            string expected =
"""
# [author]
- aid (INT) : 
- homepage (TEXT) : 
- name (TEXT) : 
- oid (INT) : 

# [domain]
- did (INT) : 
- name (TEXT) : 

# [domain_author]
- aid (INT) : 
- did (INT) : 
""";

            string[] lines = expected.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                Assert.Contains(line, tables, $"Expected line '{line}' not found in the output.");
            }
        }

        [TestMethod]
        public async Task TestGetSampleRowsInCsvFormat()
        {
            string databaseName = "architecture";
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
            List<string> tablesFilter = new List<string> { "architect", "bridge", "mill" };
            string? tables = await mcsGenerator.GetSampleRowsInCsvFormat(
                tablesFilter: tablesFilter);
            Assert.IsNotNull(tables);

            string expected =
"""
# [architect]
"id","name","nationality","gender"
"1","Frank Lloyd Wright","American","male"
"2","Frank Gehry","Canadian","male"
"3","Zaha Hadid","Iraqi, British","female"
"4","Mies Van Der Rohe","German, American","male"
"5","Le Corbusier","Swiss, French","male"

# [bridge]
"architect_id","id","name","location","length_meters","length_feet"
"1","1","Xian Ren Qiao (Fairy Bridge)","Guangxi , China","121","400"
"2","2","Landscape Arch","Arches National Park , Utah , USA","88","290"
"3","3","Kolob Arch","Zion National Park , Utah , USA","87","287"
"4","4","Aloba Arch","Ennedi Plateau , Chad","76","250"
"5","5","Morning Glory Natural Bridge","Negro Bill Canyon , Utah , USA","74","243"

# [mill]
"architect_id","id","location","name","type","built_year","notes"
"1","1","Coswarem","Le Vieux Molen","Grondzeiler","1840","Molenechos (Dutch)"
"1","2","Donceel","Moulin Bertrand","Grondzeiler","1890","Molenechos (Dutch)"
"2","3","Fexhe-le-haut-Clocher","Moulin de Fexhe","Grondzeiler","1843","Molenechos (Dutch)"
"3","4","Momalle","Moulin de Momalle","Bergmolen","1850","Molenechos (Dutch)"
"4","5","Othée","Moulin du Château","Grondzeiler","1856","Molenechos (Dutch)"
""";

            string[] lines = expected.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                Assert.Contains(line, tables, $"Expected line '{line}' not found in the output.");
            }
        }

        [TestMethod]
        public async Task TestGetPromptForTableLinking()
        {
            string databaseName = "architecture";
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
            List<string> tablesFilter = new List<string> { "architect", "bridge", "mill" };

            string databaseType = "SQLite";
            string question = "Among all chemical compounds identified in the database, what percent of compounds form a triple-bond.";
            List<string> knowledgeEvidences = new List<string>()
            {
                "triple bond refers to bond_type = '#'"
            };

            string prompt = await mcsGenerator.GetPromptForTableLinking(databaseType, null, question, knowledgeEvidences);
            Assert.IsNotNull(prompt);
        }

        [TestMethod]
        public async Task TestGetPromptForColumnLinking()
        {
            string databaseName = "architecture";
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
            List<string> tablesFilter = new List<string> { "architect", "bridge" };

            string databaseType = "SQLite";
            string question = "List the bridge's name and architect's name for the bridge of each architects.";
            List<string> knowledgeEvidences = new List<string>()
            {
                "Use the table 'bridge' to find all bridges of each architect."
            };

            string prompt = await mcsGenerator.GetPromptForColumnLinking(databaseType, tablesFilter, question, knowledgeEvidences);
            Assert.IsNotNull(prompt);
        }

    }
}
