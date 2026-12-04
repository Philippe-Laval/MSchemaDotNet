# ConnectorFactory

Factory class for creating database connector instances based on configuration.

## Overview

`ConnectorFactory` is a static factory class that simplifies the creation of database connectors. It inspects the `DatabaseType` in the configuration and returns the appropriate connector implementation.

## Features

- ✅ Simple, clean API for creating connectors
- ✅ Type-safe with proper exception handling
- ✅ Support for multiple database types (extensible)
- ✅ Currently implemented: SQLite
- ✅ Clear error messages for unsupported database types

## Basic Usage

```csharp
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Types;

var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 0,
	Type = DatabaseType.Sqlite,
	Database = "mydb.db"
};

// Create connector using factory
var connector = ConnectorFactory.CreateConnector(config);

try
{
	await connector.ConnectAsync();
	var dbInfo = await connector.GetDatabaseInfoAsync("main");
	// Use dbInfo...
}
finally
{
	await connector.DisconnectAsync();
}
```

## Supported Database Types

### Currently Implemented

| Database Type | Enum Value | Connector Class |
|--------------|------------|-----------------|
| SQLite | `DatabaseType.Sqlite` | `SqliteConnector` |
| MySQL | `DatabaseType.MySql` | `MySQLConnector` |
| PostgreSQL | `DatabaseType.PostgreSql` | `PostgreSQLConnector` |
| OceanBase Oracle | `DatabaseType.OceanBaseOracle` | `OceanBaseOracleConnector` |
| Oracle | `DatabaseType.Oracle` | `OracleConnector` |
| SQL Server | `DatabaseType.SqlServer` | `SqlServerConnector` |

## Exception Handling

### ArgumentNullException

Thrown when `config` parameter is null:

```csharp
try
{
	var connector = ConnectorFactory.CreateConnector(null!);
}
catch (ArgumentNullException ex)
{
	Console.WriteLine($"Configuration is required: {ex.Message}");
}
```

### NotSupportedException

Thrown when the database type is not yet implemented:

```csharp
var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 3306,
	Type = DatabaseType.MySql,
	Database = "mydb"
};

try
{
	var connector = ConnectorFactory.CreateConnector(config);
}
catch (NotSupportedException ex)
{
	Console.WriteLine($"MySQL not supported yet: {ex.Message}");
	// Output: MySQL connector is not yet implemented. Database type: MySql
}
```

## Complete Example

```csharp
using MSchemaDotNet.Connectors;
using MSchemaDotNet.Models;
using MSchemaDotNet.Types;

var config = new DatabaseConfig
{
	Host = "localhost",
	Port = 0,
	Type = DatabaseType.Sqlite,
	Database = @"C:\data\mydb.db",
	SampleData = new SampleDataConfig
	{
		Limit = 5,
		ExcludeBinaryData = true,
		ExcludeTextData = false
	}
};

BaseConnector connector;

try
{
	// Create connector
	connector = ConnectorFactory.CreateConnector(config);
}
catch (NotSupportedException ex)
{
	Console.WriteLine($"Database type not supported: {ex.Message}");
	return;
}

try
{
	// Connect and retrieve schema
	await connector.ConnectAsync();
	var dbInfo = await connector.GetDatabaseInfoAsync("main");

	// Use Database model
	var database = new Database(dbInfo);

	// Format for LLM
	var schema = database.ToString();
	Console.WriteLine(schema);

	// Or use as structured data
	foreach (var table in database.GetAllTables())
	{
		Console.WriteLine($"Table: {table.GetName()}");
		foreach (var column in table.GetColumns())
		{
			Console.WriteLine($"  {column.Name}: {column.Type}");
		}
	}
}
finally
{
	await connector.DisconnectAsync();
}
```

## Configuration-Driven Scenarios

### Load from JSON Configuration

```csharp
using System.Text.Json;

// Load configuration from JSON file
var jsonConfig = await File.ReadAllTextAsync("dbconfig.json");
var config = JsonSerializer.Deserialize<DatabaseConfig>(
	jsonConfig,
	new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
);

// Create connector
var connector = ConnectorFactory.CreateConnector(config!);
```

Example `dbconfig.json`:

```json
{
  "host": "localhost",
  "port": 0,
  "type": "sqlite",
  "database": "mydb.db",
  "sampleData": {
	"limit": 3,
	"excludeBinaryData": true,
	"excludeTextData": false
  }
}
```

### Multiple Database Connections

```csharp
var databases = new[]
{
	new DatabaseConfig
	{
		Type = DatabaseType.Sqlite,
		Database = "db1.db"
	},
	new DatabaseConfig
	{
		Type = DatabaseType.Sqlite,
		Database = "db2.db"
	}
};

foreach (var config in databases)
{
	var connector = ConnectorFactory.CreateConnector(config);

	try
	{
		await connector.ConnectAsync();
		var dbInfo = await connector.GetDatabaseInfoAsync("main");
		Console.WriteLine($"Database {config.Database}: {dbInfo.Tables.Count} tables");
	}
	finally
	{
		await connector.DisconnectAsync();
	}
}
```

## Graceful Degradation

Handle unsupported database types gracefully:

```csharp
var configs = GetDatabaseConfigs(); // From configuration file

foreach (var config in configs)
{
	BaseConnector? connector = null;

	try
	{
		connector = ConnectorFactory.CreateConnector(config);
	}
	catch (NotSupportedException ex)
	{
		Console.WriteLine($"Skipping {config.Type}: {ex.Message}");
		continue;
	}
	catch (ArgumentNullException ex)
	{
		Console.WriteLine($"Invalid configuration: {ex.Message}");
		continue;
	}

	try
	{
		await connector.ConnectAsync();
		// Process database...
	}
	finally
	{
		await connector.DisconnectAsync();
	}
}
```

## Type Safety

The factory returns `BaseConnector`, which is the abstract base class. This provides:

1. **Polymorphism**: All connectors implement the same interface
2. **Type Safety**: The compiler ensures correct method signatures
3. **Extensibility**: New connectors can be added without changing client code

```csharp
// All these work the same way regardless of database type
BaseConnector connector = ConnectorFactory.CreateConnector(config);

await connector.ConnectAsync();
var tables = await connector.GetTablesAsync("mydb");
var columns = await connector.GetColumnsAsync("mydb", "users");
await connector.DisconnectAsync();
```

## Adding New Connectors

To add support for a new database type:

1. Create a new connector class inheriting from `BaseConnector`:

```csharp
public sealed class MySqlConnector : BaseConnector
{
	public MySqlConnector(DatabaseConfig config) : base(config) { }

	// Implement abstract methods...
}
```

2. Update `ConnectorFactory`:

```csharp
public static BaseConnector CreateConnector(DatabaseConfig config)
{
	ArgumentNullException.ThrowIfNull(config);

	return config.Type switch
	{
		DatabaseType.Sqlite => new SqliteConnector(config),
		DatabaseType.MySql => new MySqlConnector(config), // Add new case
		// ...
	};
}
```

## Best Practices

1. **Always use the factory** instead of directly instantiating connectors
2. **Handle `NotSupportedException`** for unsupported database types
3. **Dispose connectors properly** using try-finally or using statements
4. **Validate configuration** before passing to factory
5. **Use dependency injection** for better testability

## Dependency Injection Example

```csharp
using Microsoft.Extensions.DependencyInjection;

// In Startup.cs or Program.cs
services.AddSingleton<Func<DatabaseConfig, BaseConnector>>(
	serviceProvider => config => ConnectorFactory.CreateConnector(config)
);

// In your service
public class DatabaseService
{
	private readonly Func<DatabaseConfig, BaseConnector> _connectorFactory;

	public DatabaseService(Func<DatabaseConfig, BaseConnector> connectorFactory)
	{
		_connectorFactory = connectorFactory;
	}

	public async Task<DatabaseInfo> GetDatabaseSchema(DatabaseConfig config)
	{
		var connector = _connectorFactory(config);

		try
		{
			await connector.ConnectAsync();
			return await connector.GetDatabaseInfoAsync("main");
		}
		finally
		{
			await connector.DisconnectAsync();
		}
	}
}
```

## Testing

The factory is fully tested with:

- **ConnectorFactoryTest.cs**: Unit tests (9 tests)
- **ConnectorFactoryIntegrationTest.cs**: Integration tests (7 tests)

Run tests:
```bash
dotnet test --filter FullyQualifiedName~ConnectorFactory
```

## See Also

- [BaseConnector](README.md) - Abstract base class documentation
- [SqliteConnector](SQLITE.md) - SQLite connector documentation
- [Database Model](../Models/README.md) - Database model documentation
