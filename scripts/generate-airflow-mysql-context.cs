#!/usr/bin/env dotnet
#:project ../src/Generators/Nextorm.Generators.MySql/Nextorm.Generators.MySql.csproj
#:property TargetFramework=net10.0
#:property PublishAot=false

using Nextorm.Generators.MySql;

var connectionString = Environment.GetEnvironmentVariable("AIRFLOW_MYSQL_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set AIRFLOW_MYSQL_CONNECTION to a disposable database migrated by Apache Airflow.");
    return 1;
}

MySqlSchemaGenerator.Scaffold(
    connectionString,
    "airflow",
    "src/RepositoryContext/Nextorm.Extensions.Airflow.MySql/AirflowMySqlRepositoryContext.cs",
    "Nextorm.Extensions.Airflow.MySql",
    "AirflowMySqlRepositoryContext",
    include: null,
    entityName: null,
    propertyName: null,
    clrType: static (_, declared) => declared.Trim().ToLowerInvariant() switch
    {
        "json" => "string",
        "tinyint(1)" => "bool",
        "float" => "double",
        "blob" => "byte[]",
        var text when text.StartsWith("timestamp(", StringComparison.Ordinal) => "global::System.DateTime",
        var text when text.StartsWith("char(", StringComparison.Ordinal) => "string",
        var text when text.StartsWith("binary(", StringComparison.Ordinal) ||
            text.StartsWith("varbinary(", StringComparison.Ordinal) => "byte[]",
        _ => null
    });
return 0;
