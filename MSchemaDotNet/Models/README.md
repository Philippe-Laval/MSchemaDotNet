# MSchemaDotNet.Models

This namespace provides object-oriented wrappers around the schema types defined in `MSchemaDotNet.Types`.

## Classes

### Table

Represents a database table with its metadata and provides formatting capabilities.

**Usage:**

```csharp
var tableInfo = new TableInfo
{
	Name = "Users",
	Description = "User information table",
	Columns =
	[
		new ColumnInfo
		{
			Name = "id",
			Type = "INTEGER",
			IsPrimaryKey = true,
			Description = "User ID",
			Examples = ["1", "2", "3"]
		},
		new ColumnInfo
		{
			Name = "username",
			Type = "TEXT",
			IsPrimaryKey = false,
			Description = "Username",
			Examples = ["john_doe", "jane_smith"]
		}
	]
};

var table = new Table(tableInfo);

// Access table properties
string name = table.GetName();
IReadOnlyList<ColumnInfo> columns = table.GetColumns();
ColumnInfo? idColumn = table.GetColumn("id");

// Format as string
string formatted = table.ToString();
// Output:
// # Table: Users 
// [(id: INTEGER, Primary Key, User ID, Examples: [1, 2, 3]),
//  (username: TEXT, Username, Examples: [john_doe, jane_smith])]
```

### Database

Represents a database with its metadata and tables.

**Usage:**

```csharp
var dbInfo = new DatabaseInfo
{
	Id = "ecommerce_db",
	Name = "ECommerceSystem",
	Schema = "public",
	Tables =
	[
		new TableInfo
		{
			Name = "Customers",
			Columns = [...]
		},
		new TableInfo
		{
			Name = "Orders",
			Columns = [...]
		}
	]
};

var database = new Database(dbInfo);

// Access database properties
string id = database.GetId();
string name = database.GetName();
string? schema = database.GetSchema();

// Access tables
IReadOnlyList<string> tableNames = database.GetTableNames();
Table? customersTable = database.GetTable("Customers");
IReadOnlyList<Table> allTables = database.GetAllTables();

// Format as string
string formatted = database.ToString();
// Output:
// [DB_ID] ECommerceSystem
// [Schema]
// # Table: Customers
// [(customer_id: BIGINT, Primary Key, ...)]
// # Table: Orders
// [(order_id: BIGINT, Primary Key, ...)]

// JSON serialization
var options = new JsonSerializerOptions
{
	PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
	WriteIndented = true
};

string json = JsonSerializer.Serialize(database.ToJSON(), options);
DatabaseInfo deserializedDbInfo = JsonSerializer.Deserialize<DatabaseInfo>(json, options);
var newDatabase = new Database(deserializedDbInfo);
```

## Features

- **Immutable Design**: All underlying data structures use `record` types with `init`-only properties
- **Nullable Reference Types**: Full support for nullable annotations
- **LINQ Integration**: Easy querying and filtering of tables and columns
- **JSON Serialization**: Full compatibility with `System.Text.Json`
- **Type Safety**: Strong typing throughout with no magic strings
- **Performance**: Uses `Dictionary<string, Table>` for O(1) table lookup

## String Format Specification

### Table Format
```
# Table: {tableName} 
 [(columnName: columnType[, Primary Key][, description][, Examples: [val1, val2, val3]])]
```

### Database Format
```
[DB_ID] {dbname}
[Schema]
# Table: {tableName1}
 [(column details...)]
# Table: {tableName2}
 [(column details...)]
```

## Testing

See the test files for comprehensive examples:
- `TableTest.cs` - Unit tests for Table class
- `DatabaseTest.cs` - Unit tests for Database class
- `DatabaseIntegrationTest.cs` - Integration tests with JSON serialization
