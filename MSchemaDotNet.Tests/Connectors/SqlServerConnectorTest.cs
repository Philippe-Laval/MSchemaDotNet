using System;
using System.Collections.Generic;
using System.Text;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors
{
    [TestClass]
    public sealed class SqlServerConnectorTest
    {
        private static DatabaseConfig CreateConfig_METALINE_DDM()
        {
            // Server=localhost;DatabaseName=METALINE_DDM;User Id=sa;Password=Nddclcp42;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;App=DDMExpress.ImportService

            return new DatabaseConfig
            {
                Host = "localhost",
                Port = 1433,
                Type = DatabaseType.SqlServer,
                DatabaseName = "METALINE_DDM",
                User = "sa",
                Password = "Nddclcp42",
                SampleData = new SampleDataConfig
                {
                    Limit = 3,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            };
        }

        private static DatabaseConfig CreateConfig_RSE13()
        {
            // Server=localhost;DatabaseName=RSE13;User Id=sa;Password=Nddclcp42;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;App=DDMExpress.ImportService

            return new DatabaseConfig
            {
                Host = "localhost",
                Port = 1433,
                Type = DatabaseType.SqlServer,
                DatabaseName = "RSE13",
                User = "sa",
                Password = "Nddclcp42",
                SampleData = new SampleDataConfig
                {
                    Limit = 3,
                    ExcludeBinaryData = true,
                    ExcludeTextData = false
                }
            };
        }

        [TestMethod]
        public async Task TestConnect_Success()
        {
            var config = CreateConfig_METALINE_DDM();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();
            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetDatabases()
        {
            var config = CreateConfig_METALINE_DDM();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var databases = await connector.GetDatabasesAsync();

            Assert.IsNotNull(databases);
            Assert.HasCount(15, databases);
            Assert.Contains("METALINE_DDM", databases);
            //Assert.AreEqual(_testDatabasePath, databases[0]);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetTables_METALINE_DDM()
        {
            var config = CreateConfig_METALINE_DDM();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var tables = await connector.GetTablesAsync("METALINE_DDM");

            Assert.IsNotNull(tables);
            Assert.HasCount(629, tables);
            Assert.Contains("dbo.DDM_HARDDRIVE", tables);
            Assert.Contains("dbo.DDM_BIOS", tables);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetTables_RSE13()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var tables = await connector.GetTablesAsync("RSE13");

            Assert.IsNotNull(tables);
            Assert.HasCount(150, tables);
            Assert.Contains("dbo.RSE_ASSET", tables);
            Assert.Contains("dbo.RSE_ASSET_MODEL", tables);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetColumns()
        {
            var config = CreateConfig_METALINE_DDM();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var columns = await connector.GetColumnsAsync("METALINE_DDM", "DDM_BIOS");

            Assert.IsNotNull(columns);
            Assert.HasCount(23, columns);

            var idColumn = columns.FirstOrDefault(c => c.Name == "HOST_ID");
            Assert.IsNotNull(idColumn);
            Assert.AreEqual("int(10,0)", idColumn.Type);
            Assert.IsTrue(idColumn.IsPrimaryKey);
            Assert.IsFalse(idColumn.Nullable ?? true);

            var usernameColumn = columns.FirstOrDefault(c => c.Name == "INSTANCE_KEY");
            Assert.IsNotNull(usernameColumn);
            Assert.AreEqual("nvarchar(128)", usernameColumn.Type);
            Assert.IsFalse(usernameColumn.IsPrimaryKey);
            Assert.IsTrue(usernameColumn.Nullable ?? false);

            var dateColumn = columns.FirstOrDefault(c => c.Name == "BIOS_DATE");
            Assert.IsNotNull(dateColumn);
            Assert.AreEqual("datetime", dateColumn.Type);
            Assert.IsFalse(usernameColumn.IsPrimaryKey);
            Assert.IsTrue(dateColumn.Nullable ?? false);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetSampleData()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var sampleData = await connector.GetSampleDataAsync("RSE13", "RSE_ASSET", "Name", 6);

            Assert.IsNotNull(sampleData);
            Assert.IsNotEmpty(sampleData);
            Assert.IsLessThanOrEqualTo(6, sampleData.Count);
            Assert.Contains("Dell XPS Nice", sampleData);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetSampleData_WithLimit()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var sampleData = await connector.GetSampleDataAsync("RSE13", "RSE_ASSET", "Name", 2);

            Assert.IsNotNull(sampleData);
            Assert.IsNotEmpty(sampleData);
            Assert.IsLessThanOrEqualTo(2, sampleData.Count);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetColumnsForAllTables()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var tables = await connector.GetTablesAsync("RSE13");
            var columnsByTable = await connector.GetColumnsForAllTablesAsync("RSE13", tables);

            Assert.IsNotNull(columnsByTable);
            Assert.HasCount(150, columnsByTable);

            var usersColumns = columnsByTable["dbo.RSE_ASSET"];
            Assert.IsNotNull(usersColumns);
            Assert.HasCount(19, usersColumns);

            var productsColumns = columnsByTable["dbo.RSE_ASSET_CARACTERISTIC"];
            Assert.IsNotNull(productsColumns);
            Assert.HasCount(7, productsColumns);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetSampleDataBatch()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var tableColumns = new Dictionary<string, IReadOnlyList<string>>
            {
                ["dbo.RSE_ASSET"] = new List<string> { "id", "name", "description" },
                ["dbo.RSE_ASSET_CARACTERISTIC"] = new List<string> { "ValueInteger", "ValueString" }
            };

            var sampleDataBatch = await connector.GetSampleDataBatchAsync("RSE13", tableColumns, 3);

            Assert.IsNotNull(sampleDataBatch);
            Assert.HasCount(2, sampleDataBatch);

            var usersData = sampleDataBatch["dbo.RSE_ASSET"];
            Assert.IsTrue(usersData.ContainsKey("id"));
            Assert.IsTrue(usersData.ContainsKey("name"));
            Assert.IsTrue(usersData.ContainsKey("description"));
            Assert.IsNotEmpty(usersData["name"]);

            var productsData = sampleDataBatch["dbo.RSE_ASSET_CARACTERISTIC"];
            Assert.IsTrue(productsData.ContainsKey("ValueInteger"));
            Assert.IsTrue(productsData.ContainsKey("ValueString"));
            Assert.IsNotEmpty(productsData["ValueInteger"]);

            await connector.DisconnectAsync();
        }

        [TestMethod]
        public async Task TestGetDatabaseInfo()
        {
            var config = CreateConfig_RSE13();
            var connector = new SqlServerConnector(config);

            await connector.ConnectAsync();

            var dbInfo = await connector.GetDatabaseInfoAsync("RSE13");

            Assert.IsNotNull(dbInfo);
            Assert.AreEqual("SqlServer_RSE13", dbInfo.Id);
            Assert.AreEqual("RSE13", dbInfo.Name);
            Assert.HasCount(150, dbInfo.Tables);

            var resAssetTable = dbInfo.Tables.FirstOrDefault(t => t.Name == "dbo.RSE_ASSET");
            Assert.IsNotNull(resAssetTable);
            Assert.HasCount(19, resAssetTable.Columns);

            var avatarColumn = resAssetTable.Columns.FirstOrDefault(c => c.Name == "Name");
            Assert.IsNotNull(avatarColumn);
            Assert.AreEqual(3, avatarColumn.Examples?.Count ?? 0);

            await connector.DisconnectAsync();
        }

    }
}
