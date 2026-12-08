# Nextorm.Extensions.SqlServer

Nextorm repository context for the SQL Server system catalog
(`sys.objects`, `sys.schemas`, `sys.columns`, `sys.types`, `sys.indexes` and
`sys.index_columns`).

## Usage

```csharp
using Nextorm.Extensions.SqlServer;

var catalog = new SqlServerRepositoryContext(dataContext);
var objects = catalog.SysObject.ToList();
var columns = catalog.SysColumn.Where(row => row.ObjectId == objectId).ToList();
```
