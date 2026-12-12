# Nextorm.Extensions.Airflow.Sqlite

Nextorm repository context for the Apache Airflow 3.4.0 SQLite schema.

## Installation

```sh
dotnet add package Nextorm.Extensions.Airflow.Sqlite
```

The package depends on `NextORM.Sqlite` (NextORM core provider).

## Read DAG IDs from a single C# file

With the .NET 11 SDK, save this file-based app as `ReadAirflowSqlite.cs` at the
repository root. Use a local copy of your Airflow SQLite database:

```csharp
#:project src/RepositoryContext/Nextorm.Extensions.Airflow.Sqlite/Nextorm.Extensions.Airflow.Sqlite.csproj
#:property TargetFramework=net11.0
#:property PublishAot=false

using Microsoft.Data.Sqlite;
using NextORM.Core;
using NextORM.Sqlite;
using Nextorm.Extensions.Airflow.Sqlite;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: ReadAirflowSqlite DATABASE_PATH");
    return 1;
}

var settings = new SqliteConnectionStringBuilder
{
    DataSource = args[0],
    Mode = SqliteOpenMode.ReadOnly,
};
using var connection = new SqliteConnection(settings.ToString());
connection.Open();

using var dataContext = new SqliteDataContext(
    connection, new DataContextBuilder().UseQuotedIdentifiers());
var repository = new AirflowSqliteRepositoryContext(dataContext);

var ids = repository.Dag.Query()
    .OrderBy(row => row.DagId)
    .Limit(10)
    .Select(row => row.DagId)
    .ToList();
foreach (var id in ids)
    Console.WriteLine(id);
return 0;
```

Run the file to print up to ten DAG IDs. Replace `./airflow.db`
with the path to your database:

```sh
dotnet run --file ReadAirflowSqlite.cs -- ./airflow.db
```

## Run the same query with Native AOT

On Linux x64, install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Publish the same file and run the executable against the same database:

```sh
dotnet publish ReadAirflowSqlite.cs -c Release -r linux-x64 \
  -p:PublishAot=true -o ./native
./native/ReadAirflowSqlite ./airflow.db
```
