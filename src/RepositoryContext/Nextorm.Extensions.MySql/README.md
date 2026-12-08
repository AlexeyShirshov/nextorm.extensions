# Nextorm.Extensions.MySql

Nextorm repository context for the MySQL system catalog
(`information_schema.COLUMNS`, `TABLES` and `KEY_COLUMN_USAGE`).

## Usage

```csharp
using Nextorm.Extensions.MySql;

var catalog = new MySqlRepositoryContext(dataContext);
var tables = catalog.Tables.ToList();
var columns = catalog.Columns.Where(row => row.Column1 == "app").ToList();
```
