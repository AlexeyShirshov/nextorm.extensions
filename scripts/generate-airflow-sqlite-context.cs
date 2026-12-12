#!/usr/bin/env dotnet
#:project ../src/Generators/Nextorm.Generators.Sqlite/Nextorm.Generators.Sqlite.csproj
#:property TargetFramework=net10.0
#:property PublishAot=false

using Nextorm.Generators.Sqlite;

if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: dotnet run scripts/generate-airflow-sqlite-context.cs -- <airflow.db>");
    return 1;
}

SqliteSchemaGenerator.Scaffold(
    args[0],
    "src/RepositoryContext/Nextorm.Extensions.Airflow.Sqlite/AirflowSqliteRepositoryContext.cs",
    "Nextorm.Extensions.Airflow.Sqlite",
    "AirflowSqliteRepositoryContext",
    databaseVersion: null,
    include: null,
    entityName: null,
    propertyName: null,
    clrType: static (_, declared) => declared.Trim().ToUpperInvariant() switch
    {
        "JSON" => "string",
        "TIMESTAMP" => "global::System.DateTime",
        var text when text.StartsWith("VARCHAR(", StringComparison.Ordinal) ||
            text.StartsWith("CHAR(", StringComparison.Ordinal) => "string",
        _ => null
    });
return 0;
