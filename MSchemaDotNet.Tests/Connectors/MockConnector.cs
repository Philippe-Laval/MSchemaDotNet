using Google.Protobuf.WellKnownTypes;
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Types;

namespace MSchemaDotNet.Tests.Connectors;

/// <summary>
/// Mock connector for testing purposes.
/// </summary>
internal sealed class MockConnector : BaseConnector
{
    private bool _isConnected;
    private readonly Dictionary<string, List<string>> _databaseTables = new();
    private readonly Dictionary<string, Dictionary<string, List<ColumnInfo>>> _tableColumns = new();
    private readonly Dictionary<string, Dictionary<string, List<ForeignKeyInfo>>> _tableForeignKeys = new();
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> _sampleData = new();

    public MockConnector(DatabaseConfig config) : base(config)
    {
        InitializeMockData();
    }

    public bool IsConnected => _isConnected;

    // Expose protected method for testing
    public new IReadOnlyList<ColumnInfo> FilterColumnsForSampleData(IReadOnlyList<ColumnInfo> columns)
    {
        return base.FilterColumnsForSampleData(columns);
    }

    // Expose protected methods for testing
    public new bool IsBinaryType(string type) => base.IsBinaryType(type.ToUpperInvariant());
    public new bool IsTextType(string type) => base.IsTextType(type.ToUpperInvariant());

    private void InitializeMockData()
    {
        // Database: testdb
        _databaseTables["testdb"] = new List<string> { "Users", "Orders" };

        // Tables and columns for testdb
        _tableColumns["testdb"] = new Dictionary<string, List<ColumnInfo>>
        {
            ["Users"] =
            [
                new ColumnInfo
                {
                    Name = "id",
                    Type = "BIGINT",
                    IsPrimaryKey = true,
                    Nullable = false
                },
                new ColumnInfo
                {
                    Name = "username",
                    Type = "VARCHAR(100)",
                    IsPrimaryKey = false,
                    Nullable = false
                },
                new ColumnInfo
                {
                    Name = "email",
                    Type = "VARCHAR(255)",
                    IsPrimaryKey = false,
                    Nullable = true
                },
                new ColumnInfo
                {
                    Name = "profile_image",
                    Type = "BLOB",
                    IsPrimaryKey = false,
                    Nullable = true
                },
                new ColumnInfo
                {
                    Name = "bio",
                    Type = "TEXT",
                    IsPrimaryKey = false,
                    Nullable = true
                }
            ],
            ["Orders"] =
            [
                new ColumnInfo
                {
                    Name = "order_id",
                    Type = "BIGINT",
                    IsPrimaryKey = true,
                    Nullable = false
                },
                new ColumnInfo
                {
                    Name = "user_id",
                    Type = "BIGINT",
                    IsPrimaryKey = false,
                    Nullable = false
                },
                new ColumnInfo
                {
                    Name = "total",
                    Type = "DECIMAL(10,2)",
                    IsPrimaryKey = false,
                    Nullable = false
                }
            ]
        };

        // Foreign keys for testdb
        _tableForeignKeys["testdb"] = new Dictionary<string, List<ForeignKeyInfo>>
        {
            ["Orders"] =
            [
                new ForeignKeyInfo(
                    ForeignKeyName: "FK_Orders_Users",
                    SourceSchema: "dbo",
                    SourceTable: "Orders",
                    TargetSchema: "dbo",
                    TargetTable: "Users",
                    DeleteAction: "CASCADE",
                    UpdateAction: "CASCADE",
                    IsDisabled: false,
                    IsNotTrusted: false,
                    Match: null,
                    Columns:
                    [
                        new ForeignKeyColumnInfo(
                            ColumnOrder: 1,
                            SourceColumn: "user_id",
                            TargetColumn: "id")
                    ])
            ]
        };

        // Sample data
        _sampleData["testdb"] = new Dictionary<string, Dictionary<string, List<string>>>
        {
            ["Users"] = new Dictionary<string, List<string>>
            {
                ["id"] = ["1", "2", "3"],
                ["username"] = ["alice", "bob", "charlie"],
                ["email"] = ["alice@example.com", "bob@example.com", "charlie@example.com"],
                ["profile_image"] = ["<binary data>", "<binary data>", "<binary data>"],
                ["bio"] = ["Long bio text...", "Another long bio...", "More text..."]
            },
            ["Orders"] = new Dictionary<string, List<string>>
            {
                ["order_id"] = ["101", "102", "103"],
                ["user_id"] = ["1", "2", "1"],
                ["total"] = ["99.99", "149.50", "250.00"]
            }
        };
    }

    public override Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        _isConnected = true;
        return Task.CompletedTask;
    }

    public override Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _isConnected = false;
        return Task.CompletedTask;
    }

    public override Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> databases = _databaseTables.Keys.ToList();
        return Task.FromResult(databases);
    }

    public override Task<IReadOnlyList<string>> GetTablesAsync(string database, CancellationToken cancellationToken = default)
    {
        if (_databaseTables.TryGetValue(database, out var tables))
        {
            IReadOnlyList<string> result = tables;
            return Task.FromResult(result);
        }

        return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    public override Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string database,
        string table,
        CancellationToken cancellationToken = default)
    {
        if (_tableColumns.TryGetValue(database, out var tables) &&
            tables.TryGetValue(table, out var columns))
        {
            IReadOnlyList<ColumnInfo> result = columns;
            return Task.FromResult(result);
        }

        return Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());
    }

    public override Task<IReadOnlyList<string>> GetSampleDataAsync(
        string database,
        string table,
        string columnName,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (_sampleData.TryGetValue(database, out var dbData) &&
            dbData.TryGetValue(table, out var tableData) &&
            tableData.TryGetValue(columnName, out var data))
        {
            var limitValue = limit ?? 3;
            IReadOnlyList<string> result = data.Take(limitValue).ToList();
            return Task.FromResult(result);
        }

        return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    public override async Task<IReadOnlyList<string>> GetSampleInCsvFormatAsync(
        string database,
        string table,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var result = new List<string>();

        try
        {
            IReadOnlyList<ColumnInfo> columns = await GetColumnsAsync(database, table, cancellationToken);

            string csvHeader = string.Join(",", columns.Select(c => AlwaysEscapeCsv(c.Name)));
            result.Add(csvHeader);

            if (_sampleData.TryGetValue(database, out var dbData) &&
                dbData.TryGetValue(table, out var tableData))
            {
                List<string> columnNames = columns.Select(c => c.Name).ToList();

                int maxCount = 0;
                foreach (var columnName in columnNames)
                {
                    if (tableData.TryGetValue(columnName, out List<string>? data))
                    {
                        if (data is not null)
                        {
                            if (data.Count > maxCount)
                            {
                                maxCount = data.Count;
                            }
                        }
                    }
                }

                var limitValue = limit ?? 3;

                if (maxCount == 0)
                {
                    return result;
                }

                if (maxCount < limitValue)
                {
                    limitValue = maxCount;
                }

                for (int index = 0; index < limitValue; index++)
                {
                    string csvRow = string.Join(",", columnNames.Select(columnName =>
                    {
                        if (tableData.TryGetValue(columnName, out var data))
                        {
                            if (data is not null && index < data.Count)
                            {
                                return AlwaysEscapeCsv(data[index]);
                            }
                            else
                            {
                                return AlwaysEscapeCsv(null);
                            }   
                        }
                        return AlwaysEscapeCsv(null);
                    }));

                    result.Add(csvRow);
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to get sample data for {database}.{table}: {ex.Message}");
            return Array.Empty<string>();
        }
    }


    public override Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, CancellationToken cancellationToken = default)
    {
        if (_tableForeignKeys.TryGetValue(database, out var tables))
        {
            var allForeignKeys = tables.Values.SelectMany(fk => fk).ToList();
            IReadOnlyList<ForeignKeyInfo> result = allForeignKeys;
            return Task.FromResult(result);
        }

        return Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(Array.Empty<ForeignKeyInfo>());
    }

    public override Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string database, string table, CancellationToken cancellationToken = default)
    {
        if (_tableForeignKeys.TryGetValue(database, out var tables) &&
            tables.TryGetValue(table, out var foreignKeys))
        {
            IReadOnlyList<ForeignKeyInfo> result = foreignKeys;
            return Task.FromResult(result);
        }

        return Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(Array.Empty<ForeignKeyInfo>());
    }
}
