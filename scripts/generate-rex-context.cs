#!/usr/bin/env dotnet
#:project ../src/Generators/Nextorm.Generators.Sqlite/Nextorm.Generators.Sqlite.csproj
#:property TargetFramework=net10.0
#:property PublishAot=false

using Nextorm.Generators.Sqlite;

if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: dotnet run scripts/generate-rex-context.cs -- <snapshot.db>");
    return 1;
}

SqliteSchemaGenerator.Scaffold(
    args[0],
    "src/RepositoryContext/Nextorm.Extensions.Rex/RexSqliteRepositoryContext.cs",
    "Nextorm.Extensions.Rex",
    "RexSqliteRepositoryContext",
    "1.0.1");
return 0;
