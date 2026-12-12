# Nextorm.Extensions.Airflow.MySql

Nextorm repository context for the Apache Airflow 3.4.0 MySQL schema.

## Installation

```sh
dotnet add package Nextorm.Extensions.Airflow.MySql
```

The package depends on `NextORM.MySql` and `NextORM.MariaDb` (NextORM core providers); use the one matching your server.

## Read DAG IDs from a single C# file

With the .NET 11 SDK, save this file-based app as `ReadAirflowMySql.cs` at the
repository root. Use an account with read access to the Airflow metadata database:

```csharp
#:project src/RepositoryContext/Nextorm.Extensions.Airflow.MySql/Nextorm.Extensions.Airflow.MySql.csproj
#:property TargetFramework=net11.0
#:property PublishAot=false

using MySqlConnector;
using NextORM.Core;
using NextORM.MySql;
using Nextorm.Extensions.Airflow.MySql;

var connectionString = Environment.GetEnvironmentVariable("NEXTORM_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set NEXTORM_CONNECTION to a MySQL connection string.");
    return 1;
}

using var connection = new MySqlConnection(connectionString);
connection.Open();

using var dataContext = new MySqlDataContext(
    connection, new DataContextBuilder().UseQuotedIdentifiers());
var repository = new AirflowMySqlRepositoryContext(dataContext);

var ids = repository.Dag.Query()
    .OrderBy(row => row.DagId)
    .Limit(10)
    .Select(row => row.DagId)
    .ToList();
foreach (var id in ids)
    Console.WriteLine(id);
return 0;
```

Set `NEXTORM_CONNECTION` to your MySQL connection string, including the
Airflow database. Run the file to print up to ten DAG IDs:

```sh
dotnet run --file ReadAirflowMySql.cs
```

## Run the same query with Native AOT

On Linux x64, install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Keep `NEXTORM_CONNECTION` set, then publish and run the executable:

```sh
dotnet publish ReadAirflowMySql.cs -c Release -r linux-x64 \
  -p:PublishAot=true -o ./native
./native/ReadAirflowMySql
```
