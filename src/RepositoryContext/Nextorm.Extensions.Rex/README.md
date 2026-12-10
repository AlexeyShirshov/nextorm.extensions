# Nextorm.Extensions.Rex

Nextorm repository context for the Rex 1.0.1 SQLite schema.

The Rex server keeps its state in a SQLite database at
`servers/<id>/snapshot/snapshot.db` below its state directory
(`~/.local/state/rex` on Linux, `~/Library/Application Support/rex` on macOS,
`%LocalAppData%\rex` on Windows). Stop the server before copying the
database, or copy `snapshot.db` together with its `-wal` and `-shm` files.
The session layout and block options are stored as JSON in the `layout`
and `options` columns.

## Installation

```sh
dotnet add package Nextorm.Extensions.Rex
```

The package depends on `NextORM.Sqlite` (NextORM core provider).

## Read sessions from a single C# file

With the .NET 11 SDK, save this file-based app as `ReadRex.cs` at the
repository root. Use a local copy of your Rex snapshot database:

```csharp
#:project src/RepositoryContext/Nextorm.Extensions.Rex/Nextorm.Extensions.Rex.csproj
#:property TargetFramework=net11.0
#:property PublishAot=false

using Microsoft.Data.Sqlite;
using NextORM.Core;
using NextORM.Sqlite;
using Nextorm.Extensions.Rex;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: ReadRex DATABASE_PATH");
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
var repository = new RexSqliteRepositoryContext(dataContext);

var rows = repository.Sessions.Query()
    .OrderBy(row => row.Position)
    .Limit(10)
    .Select(row => new { row.Id, row.Label })
    .ToList();
foreach (var row in rows)
    Console.WriteLine($"{row.Id}: {row.Label}");
return 0;
```

Run the file to print up to ten session IDs and labels. Replace `./snapshot.db`
with the path to your database copy:

```sh
dotnet run --file ReadRex.cs -- ./snapshot.db
```

## Run the same query with Native AOT

On Linux x64, install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Publish the same file and run the executable against the same database:

```sh
dotnet publish ReadRex.cs -c Release -r linux-x64 \
  -p:PublishAot=true -o ./native
./native/ReadRex ./snapshot.db
```
