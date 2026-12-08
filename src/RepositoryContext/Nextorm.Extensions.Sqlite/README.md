# Nextorm.Extensions.Sqlite

Nextorm repository context for the SQLite system catalog:
`sqlite_schema`, `pragma_table_list` and `pragma_table_xinfo`.

## Usage

```csharp
using NextORM.Core;
using NextORM.Sqlite;
using Nextorm.Extensions.Sqlite;

using var connection = new SqliteConnection("Data Source=app.db;Mode=ReadOnly");
connection.Open();
using var dataContext = new SqliteDataContext(connection, new DataContextBuilder().UseQuotedIdentifiers());

var catalog = new SqliteRepositoryContext(dataContext);
var tables = catalog.TableList
    .Where(row => row.Column0 == "main" && row.Column2 == "table")
    .ToList();
```

`Schema` exposes `sqlite_schema` rows (`type`, `name`, `tbl_name`, `sql`),
`TableList` exposes `pragma_table_list`, and `TableXinfo` exposes
`pragma_table_xinfo` columns for a table named by `TableArgument`.

Attach a database (`ATTACH DATABASE ... AS archive`) and read its catalog with
`catalog.Schema.WithDatabase("archive")`.
