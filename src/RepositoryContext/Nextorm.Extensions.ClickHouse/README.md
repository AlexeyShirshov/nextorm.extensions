# Nextorm.Extensions.ClickHouse

Nextorm repository context for the ClickHouse system catalog
(`system.columns` and `system.tables`).

## Usage

```csharp
using Nextorm.Extensions.ClickHouse;

var catalog = new ClickHouseRepositoryContext(dataContext);
var tables = catalog.Tables.ToList();
var columns = catalog.Columns.Where(row => row.Database == "app").ToList();
```
