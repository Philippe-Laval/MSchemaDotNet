# BaseConnector - Practical Examples

This document provides practical examples of using the `BaseConnector` class.

## Example 1: Basic Connection and Query

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret",
	Database = "mydb"
};

var connector = new PostgreSqlConnector(config);

try
{
	// Connect to database
	await connector.ConnectAsync();

	// List all databases
	var databases = await connector.GetDatabasesAsync();
	Console.WriteLine($"Found {databases.Count} databases");

	// List all tables in a database
	var tables = await connector.GetTablesAsync("mydb");
	foreach (var table in tables)
	{
		Console.WriteLine($"Table: {table}");
	}

	// Get columns for a specific table
	var columns = await connector.GetColumnsAsync("mydb", "users");
	foreach (var column in columns)
	{
		Console.WriteLine($"  {column.Name}: {column.Type} (PK: {column.IsPrimaryKey})");
	}
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 2: Get Complete Database Information

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 3306,
	Type = DatabaseType.MySql,
	User = "root",
	Password = "password",
	SampleData = new SampleDataConfig
	{
		Limit = 5,
		ExcludeBinaryData = true,
		ExcludeTextData = false
	}
};

var connector = new MySqlConnector(config);

try
{
	await connector.ConnectAsync();

	// Get complete database information with sample data
	var dbInfo = await connector.GetDatabaseInfoAsync("mydb");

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

## Example 3: Use with Database Model

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret",
	SampleData = new SampleDataConfig { Limit = 3 }
};

var connector = new PostgreSqlConnector(config);

try
{
	await connector.ConnectAsync();

	// Get database information
	var dbInfo = await connector.GetDatabaseInfoAsync("mydb");

	// Create Database model for easier querying
	var database = new Database(dbInfo);

	// Use Database API
	Console.WriteLine($"Database: {database.GetName()}");

	var tableNames = database.GetTableNames();
	Console.WriteLine($"Tables: {string.Join(", ", tableNames)}");

	// Get specific table
	var usersTable = database.GetTable("users");
	if (usersTable != null)
	{
		Console.WriteLine($"\nUsers table has {usersTable.GetColumns().Count} columns");

		// Get specific column
		var emailColumn = usersTable.GetColumn("email");
		if (emailColumn != null)
		{
			Console.WriteLine($"Email column type: {emailColumn.Type}");
			Console.WriteLine($"Email examples: {string.Join(", ", emailColumn.Examples ?? [])}");
		}
	}

	// Format as string for LLM prompt
	var formatted = database.ToString();
	Console.WriteLine("\n=== Formatted for LLM ===");
	Console.WriteLine(formatted);
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 4: Batch Operations for Performance

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret"
};

var connector = new PostgreSqlConnector(config);

try
{
	await connector.ConnectAsync();

	var tables = await connector.GetTablesAsync("mydb");

	// Batch retrieve all columns (single optimized query vs N queries)
	var columnsByTable = await connector.GetColumnsForAllTablesAsync("mydb", tables);

	Console.WriteLine($"Retrieved columns for {columnsByTable.Count} tables");

	// Prepare batch sample data request
	var tableColumns = new Dictionary<string, IReadOnlyList<string>>();
	foreach (var kvp in columnsByTable)
	{
		tableColumns[kvp.Key] = kvp.Value.Select(c => c.Name).ToList();
	}

	// Batch retrieve all sample data (optimized query vs N*M queries)
	var sampleDataBatch = await connector.GetSampleDataBatchAsync("mydb", tableColumns, 5);

	Console.WriteLine($"Retrieved sample data for {sampleDataBatch.Count} tables");
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 5: Custom Filtering with Configuration

```csharp
// Configuration 1: Exclude all large data types
var configMinimal = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	SampleData = new SampleDataConfig
	{
		Limit = 3,
		ExcludeBinaryData = true,  // Skip BLOB, BINARY, etc.
		ExcludeTextData = true      // Skip TEXT, CLOB, etc.
	}
};

// Configuration 2: Include everything
var configComplete = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	SampleData = new SampleDataConfig
	{
		Limit = 10,
		ExcludeBinaryData = false,
		ExcludeTextData = false
	}
};

// Use different configurations based on requirements
var connector = new PostgreSqlConnector(configMinimal);

try
{
	await connector.ConnectAsync();

	// Only non-binary, non-text columns will have sample data
	var dbInfo = await connector.GetDatabaseInfoAsync("mydb");

	// Process dbInfo...
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 6: JSON Serialization and Storage

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret"
};

var connector = new PostgreSqlConnector(config);

try
{
	await connector.ConnectAsync();

	// Get database information
	var dbInfo = await connector.GetDatabaseInfoAsync("mydb");

	// Serialize to JSON
	var options = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		WriteIndented = true
	};

	var json = JsonSerializer.Serialize(dbInfo, options);

	// Save to file
	await File.WriteAllTextAsync("schema.json", json);
	Console.WriteLine("Schema saved to schema.json");

	// Later: Load from file
	var loadedJson = await File.ReadAllTextAsync("schema.json");
	var loadedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(loadedJson, options);

	// Use loaded information
	var database = new Database(loadedDbInfo!);
	Console.WriteLine($"Loaded database: {database.GetName()}");
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 7: Error Handling

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "wrong_password"
};

var connector = new PostgreSqlConnector(config);

try
{
	await connector.ConnectAsync();
}
catch (Exception ex)
{
	Console.WriteLine($"Connection failed: {ex.Message}");
	return;
}

try
{
	var tables = await connector.GetTablesAsync("nonexistent_db");
	Console.WriteLine($"Tables found: {tables.Count}");
}
catch (Exception ex)
{
	Console.WriteLine($"Query failed: {ex.Message}");
}
finally
{
	try
	{
		await connector.DisconnectAsync();
	}
	catch (Exception ex)
	{
		Console.WriteLine($"Disconnect failed: {ex.Message}");
	}
}
```

## Example 8: Cancellation Support

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret"
};

var connector = new PostgreSqlConnector(config);
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

try
{
	await connector.ConnectAsync(cts.Token);

	// Long-running operation with timeout
	var dbInfo = await connector.GetDatabaseInfoAsync("large_database", cts.Token);

	Console.WriteLine($"Retrieved information for {dbInfo.Tables.Count} tables");
}
catch (OperationCanceledException)
{
	Console.WriteLine("Operation was cancelled (timeout or manual cancellation)");
}
finally
{
	await connector.DisconnectAsync();
}
```

## Example 9: Multi-Database Processing

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 5432,
	Type = DatabaseType.PostgreSql,
	User = "admin",
	Password = "secret"
};

var connector = new PostgreSqlConnector(config);

try
{
	await connector.ConnectAsync();

	// Get all databases
	var databases = await connector.GetDatabasesAsync();

	// Process each database
	foreach (var dbName in databases)
	{
		Console.WriteLine($"\nProcessing database: {dbName}");

		try
		{
			var dbInfo = await connector.GetDatabaseInfoAsync(dbName);
			Console.WriteLine($"  Tables: {dbInfo.Tables.Count}");

			var totalColumns = dbInfo.Tables.Sum(t => t.Columns.Count);
			Console.WriteLine($"  Total columns: {totalColumns}");
		}
		catch (Exception ex)
		{
			Console.WriteLine($"  Error: {ex.Message}");
		}
	}
}
finally
{
	await connector.DisconnectAsync();
}
```

## Best Practices

1. **Always use `try-finally`** to ensure `DisconnectAsync()` is called
2. **Use `CancellationToken`** for long-running operations
3. **Leverage batch methods** (`GetColumnsForAllTablesAsync`, `GetSampleDataBatchAsync`) for better performance
4. **Configure `SampleData`** appropriately to avoid retrieving large binary or text data
5. **Handle exceptions** gracefully, especially for connection errors
6. **Cache `DatabaseInfo`** results when possible to avoid repeated queries
7. **Use JSON serialization** to persist schema information
8. **Combine with `Database` model** for easier querying and formatting
