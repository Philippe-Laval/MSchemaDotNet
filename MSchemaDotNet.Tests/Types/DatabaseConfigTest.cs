using MSchemaDotNet.Types;
using System.Text.Json;

namespace MSchemaDotNet.Tests.Types
{
    [TestClass]
    public sealed class DatabaseConfigTest
    {
        [TestMethod]
        public void TestConstructor()
        {
            var config = new DatabaseConfig
            {
                Host = "localhost",
                Port = 5432,
                Type = DatabaseType.PostgreSql,
                User = "admin",
                Password = "secret",
                DatabaseName = "asset_db",
                SampleData = new SampleDataConfig
                {
                    Limit = 5,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            };

            Assert.AreEqual("localhost", config.Host);
            Assert.AreEqual(5432, config.Port);
            Assert.AreEqual(DatabaseType.PostgreSql, config.Type);
            Assert.AreEqual("admin", config.User);
            Assert.AreEqual("secret", config.Password);
            Assert.AreEqual("asset_db", config.DatabaseName);
            Assert.IsNotNull(config.SampleData);
            Assert.AreEqual(5, config.SampleData?.Limit);
            Assert.IsTrue(config.SampleData?.ExcludeBinaryData);
            Assert.IsFalse(config.SampleData?.ExcludeTextData);


            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(config, options);
            Assert.IsNotNull(json);
        }
    }
}
