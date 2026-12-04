# SqliteConnector

SQLite database connector implementation using `Microsoft.Data.Sqlite`.

## Features

- ✅ Full implementation of `BaseConnector` abstract methods
- ✅ Optimized batch operations for column and sample data retrieval
- ✅ SQL injection protection through identifier quoting
- ✅ Read-only mode for safety
- ✅ Support for special characters in table/column names
- ✅ Graceful error handling
- ✅ Comprehensive test coverage (28 tests)

## Installation

Add the following package reference to your project:

```xml
<PackageReference Include="Microsoft.Data.Sqlite" Version="10.0.9" />
```

## Basic Usage

```csharp
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Types;

var config = new DatabaseConfig
{
	Host = "localhost", // Not used for SQLite
	Port = 0,           // Not used for SQLite
	Type = DatabaseType.Sqlite,
	DatabasePath = @"C:\data\mydb.db", // Path to SQLite database file
	DatabaseName = Path.GetFileNameWithoutExtension(@"C:\data\mydb.db"),
	SampleData = new SampleDataConfig
	{
		Limit = 3,
		ExcludeBinaryData = true,
		ExcludeTextData = false
	}
};

var connector = new SqliteConnector(config);

try
{
	await connector.ConnectAsync();

	// Get database information
	var dbInfo = await connector.GetDatabaseInfoAsync("main");

	Console.WriteLine($"Database: {dbInfo.Name}");
	Console.WriteLine($"Tables: {dbInfo.Tables.Count}");

	foreach (var table in dbInfo.Tables)
	{
		Console.WriteLine($"\nTable: {table.Name}");
		foreach (var column in table.Columns)
		{
			Console.Write($"  {column.Name}: {column.Type}");
			if (column.Examples?.Count > 0)
			{
				Console.Write($" (Examples: {string.Join(", ", column.Examples)})");
			}
			Console.WriteLine();
		}
	}
}
finally
{
	await connector.DisconnectAsync();
}
```

## Advanced Usage

### Using with Database Model

```csharp
var connector = new SqliteConnector(config);
await connector.ConnectAsync();

var dbInfo = await connector.GetDatabaseInfoAsync("main");
var database = new Database(dbInfo);

// Query using Database API
var tableNames = database.GetTableNames();
var usersTable = database.GetTable("users");
var emailColumn = usersTable?.GetColumn("email");

// Format for LLM prompt
var formatted = database.ToString();
Console.WriteLine(formatted);

await connector.DisconnectAsync();
```

### Saving Schema to JSON

```csharp
var connector = new SqliteConnector(config);
await connector.ConnectAsync();

var dbInfo = await connector.GetDatabaseInfoAsync("main");

var options = new JsonSerializerOptions
{
	PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
	WriteIndented = true
};

var json = JsonSerializer.Serialize(dbInfo, options);
await File.WriteAllTextAsync("schema.json", json);

await connector.DisconnectAsync();
```

### Batch Operations

The `SqliteConnector` overrides the batch methods for optimized performance:

```csharp
var connector = new SqliteConnector(config);
await connector.ConnectAsync();

var tables = await connector.GetTablesAsync("main");

// Optimized: Get columns for all tables
var columnsByTable = await connector.GetColumnsForAllTablesAsync("main", tables);

// Optimized: Get sample data for multiple tables/columns
var tableColumns = new Dictionary<string, IReadOnlyList<string>>
{
	["users"] = new[] { "id", "username", "email" },
	["orders"] = new[] { "order_id", "total" }
};

var sampleDataBatch = await connector.GetSampleDataBatchAsync("main", tableColumns, 5);

await connector.DisconnectAsync();
```

## Configuration

### Database Path

The `Database` property in `DatabaseConfig` must contain the path to the SQLite database file:

```csharp
var config = new DatabaseConfig
{
	Database = @"C:\data\mydb.db", // Absolute path
	// or
	Database = "mydb.db",           // Relative path
	// or
	Database = ":memory:",          // In-memory database
	// ...
};
```

### Read-Only Mode

The connector opens databases in **read-only mode** by default for safety. This prevents accidental modifications.

### Sample Data Filtering

Configure which columns should have sample data collected:

```csharp
var config = new DatabaseConfig
{
	Database = "mydb.db",
	SampleData = new SampleDataConfig
	{
		Limit = 5,                    // Get 5 examples per column
		ExcludeBinaryData = true,     // Skip BLOB columns
		ExcludeTextData = false       // Include TEXT columns
	}
};
```

## SQLite-Specific Features

### PRAGMA Support

The connector uses SQLite's `PRAGMA table_info` to retrieve column metadata efficiently.

### Identifier Quoting

Table and column names are automatically quoted with double quotes and escaped to prevent SQL injection:

```csharp
// Safe handling of special characters
var columns = await connector.GetColumnsAsync("main", "table with spaces");
var samples = await connector.GetSampleDataAsync("main", "table", "column-with-dashes");
```

### NULL Filtering

Sample data automatically filters out NULL values and empty strings:

```csharp
var samples = await connector.GetSampleDataAsync("main", "users", "email", 5);
// Returns only non-null, non-empty email values
```

## Error Handling

The connector handles errors gracefully:

- **Connection errors**: Throws `InvalidOperationException` if database path is missing
- **Query errors**: Returns empty collections instead of throwing
- **Sample data errors**: Logs warning and returns empty array

```csharp
try
{
	await connector.ConnectAsync();
	var tables = await connector.GetTablesAsync("main");
}
catch (InvalidOperationException ex)
{
	Console.WriteLine($"Connection error: {ex.Message}");
}
catch (SqliteException ex)
{
	Console.WriteLine($"SQLite error: {ex.Message}");
}
finally
{
	await connector.DisconnectAsync();
}
```

## Performance Considerations

### Batch Operations

For large databases with many tables, use batch methods:

```csharp
// Less efficient: N individual queries
foreach (var table in tables)
{
	var columns = await connector.GetColumnsAsync("main", table);
}

// More efficient: Single batch call
var columnsByTable = await connector.GetColumnsForAllTablesAsync("main", tables);
```

### Sample Data Limits

Control the number of examples to retrieve:

```csharp
var config = new DatabaseConfig
{
	Database = "large_db.db",
	SampleData = new SampleDataConfig
	{
		Limit = 3, // Only get 3 examples (faster)
		ExcludeBinaryData = true,
		ExcludeTextData = true // Exclude large text columns
	}
};
```

## Testing

The connector has comprehensive test coverage:

- **SqliteConnectorTest.cs**: 17 unit tests
- **SqliteConnectorIntegrationTest.cs**: 8 integration tests

Run tests:
```bash
dotnet test
```

## Examples

See the test files for complete examples:
- `SqliteConnectorTest.cs` - Basic operations
- `SqliteConnectorIntegrationTest.cs` - Complete workflows

## Limitations

1. **Single Database**: SQLite only supports one database per file, so `GetDatabasesAsync()` always returns a single entry
2. **No Foreign Key Metadata**: Foreign key information is not automatically retrieved (would require parsing `PRAGMA foreign_key_list`)
3. **Read-Only**: Database is opened in read-only mode for safety

## Comparison with TypeScript

| TypeScript (better-sqlite3) | C# (Microsoft.Data.Sqlite) |
|---------------------------|---------------------------|
| Synchronous API | Asynchronous API |
| `db.prepare().all()` | `await reader.ReadAsync()` |
| `Map<K, V>` | `Dictionary<K, V>` |
| Implicit quoting | Explicit `QuoteIdentifier()` |
| `console.warn()` | `Console.WriteLine()` |

## Thread Safety

The connector is **not thread-safe**. Each thread should use its own connector instance:

```csharp
// ❌ Don't share connector across threads
var connector = new SqliteConnector(config);

// ✅ Create separate instance per thread
await Task.Run(() =>
{
	var threadConnector = new SqliteConnector(config);
	// ... use threadConnector
});
```

## Disposal

The connector properly disposes of SQLite connections:

```csharp
var connector = new SqliteConnector(config);
try
{
	await connector.ConnectAsync();
	// ... use connector
}
finally
{
	await connector.DisconnectAsync(); // Properly closes and disposes connection
}
```

## See Also

- [BaseConnector](README.md) - Abstract base class documentation
- [Database Model](../Models/README.md) - Database model documentation
- [Examples](EXAMPLES.md) - More usage examples
