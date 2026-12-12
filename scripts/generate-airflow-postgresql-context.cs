#!/usr/bin/env dotnet
#:project ../src/Generators/Nextorm.Generators.PostgreSql/Nextorm.Generators.PostgreSql.csproj
#:property TargetFramework=net10.0
#:property PublishAot=false

using Nextorm.Generators.PostgreSql;

var connectionString = Environment.GetEnvironmentVariable("AIRFLOW_POSTGRES_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set AIRFLOW_POSTGRES_CONNECTION to a disposable database migrated by Apache Airflow.");
    return 1;
}

PostgreSqlSchemaGenerator.Scaffold(
    connectionString,
    "src/RepositoryContext/Nextorm.Extensions.Airflow.PostgreSql/AirflowPostgreSqlRepositoryContext.cs",
    "Nextorm.Extensions.Airflow.PostgreSql",
    "AirflowPostgreSqlRepositoryContext",
    include: null,
    entityName: null,
    propertyName: null,
    clrType: static (_, declared) => declared switch
    {
        "timestamptz" => "global::System.DateTime",
        _ => null
    });
return 0;
