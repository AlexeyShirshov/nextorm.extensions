# Nextorm.Extensions.MariaDb

Nextorm repository context for the MariaDB system catalog
(`information_schema.COLUMNS`, `TABLES` and `KEY_COLUMN_USAGE`).

## Usage

```csharp
using Nextorm.Extensions.MariaDb;

var catalog = new MariaDbRepositoryContext(dataContext);
var tables = catalog.Tables.ToList();
var columns = catalog.Columns.Where(row => row.Column1 == "app").ToList();
```
