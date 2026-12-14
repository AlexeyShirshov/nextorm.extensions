# Nextorm.Extensions.Airflow.PostgreSql

Nextorm repository context for the Apache Airflow 3.4.1 PostgreSQL schema.

## Installation

```sh
dotnet add package Nextorm.Extensions.Airflow.PostgreSql
```

The package depends on `NextORM.Postgres` (NextORM core provider).

## Read DAG IDs from a single C# file

With the .NET 11 SDK, save this file-based app as `ReadAirflowPostgreSql.cs` at the
repository root. Use an account with read access to the Airflow metadata database:

```csharp
#:project src/RepositoryContext/Nextorm.Extensions.Airflow.PostgreSql/Nextorm.Extensions.Airflow.PostgreSql.csproj
#:property TargetFramework=net11.0
#:property PublishAot=false

using Npgsql;
using NextORM.Core;
using NextORM.Postgres;
using Nextorm.Extensions.Airflow.PostgreSql;

var connectionString = Environment.GetEnvironmentVariable("NEXTORM_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set NEXTORM_CONNECTION to a PostgreSQL connection string.");
    return 1;
}

using var connection = new NpgsqlConnection(connectionString);
connection.Open();

using var dataContext = new PostgresDataContext(
    connection, new DataContextBuilder().UseQuotedIdentifiers());
var repository = new AirflowPostgreSqlRepositoryContext(dataContext);

var ids = repository.Dag.Query()
    .OrderBy(row => row.DagId)
    .Limit(10)
    .Select(row => row.DagId)
    .ToList();
foreach (var id in ids)
    Console.WriteLine(id);
return 0;
```

Set `NEXTORM_CONNECTION` to your PostgreSQL connection string. Run the file
to print up to ten DAG IDs:

```sh
dotnet run --file ReadAirflowPostgreSql.cs
```

## Run the same query with Native AOT

On Linux x64, install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Keep `NEXTORM_CONNECTION` set, then publish and run the executable:

```sh
dotnet publish ReadAirflowPostgreSql.cs -c Release -r linux-x64 \
  -p:PublishAot=true -o ./native
./native/ReadAirflowPostgreSql
```
