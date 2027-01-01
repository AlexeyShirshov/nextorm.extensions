using System.Globalization;
using System.Text;
using Nextorm.Extensions.PostgreSql.Catalog;
using Nextorm.Extensions.PostgreSql.PgCatalog;
using Npgsql;
using NextORM.Core;
using NextORM.Postgres;

namespace Nextorm.Generators.PostgreSql;

public static class PostgreSqlSchemaGenerator
{
    public static void Generate(string connectionString, string outputPath) =>
        Generate(connectionString, outputPath, "PostgreSqlDatabaseMappings", "PostgreSqlRepositoryContext", false);

    public static void Generate(string connectionString, string outputPath, string targetNamespace, string contextName, bool publicContext) =>
        Generate(connectionString, outputPath, targetNamespace, contextName, publicContext, splitModels: false);

    public static void Scaffold(string connectionString, string outputPath, string targetNamespace, string contextName) =>
        Generate(connectionString, outputPath, targetNamespace, contextName, publicContext: true, splitModels: true);

    public static void Scaffold(string connectionString, string outputPath, string targetNamespace, string contextName,
        global::Nextorm.Scaffold.IScaffoldInterceptor interceptor, bool singleFile = false, string? schema = null,
        Func<string, bool>? includeSchema = null) =>
        Generate(connectionString, outputPath, targetNamespace, contextName, true, !singleFile,
            interceptor.IncludeObject, interceptor.GetEntityName, interceptor.GetPropertyName, interceptor.GetClrType, schema, includeSchema);

    public static void Scaffold(string connectionString, string outputPath, string targetNamespace, string contextName,
        Func<string, bool>? include, Func<string, string>? entityName,
        Func<string, string, string>? propertyName, Func<string, string, string?>? clrType) =>
        Generate(connectionString, outputPath, targetNamespace, contextName, true, true, include, entityName, propertyName, clrType);

    public static void Scaffold(string connectionString, string outputPath, string targetNamespace, string contextName,
        Func<string, string, string?> clrType, Func<string, string, string?> converterType) =>
        Scaffold(connectionString, outputPath, targetNamespace, contextName, include: null, clrType, converterType);

    /// <summary>Scaffolds selected database objects with custom CLR and converter types.</summary>
    public static void Scaffold(string connectionString, string outputPath, string targetNamespace, string contextName,
        Func<string, bool>? include, Func<string, string, string?> clrType, Func<string, string, string?> converterType) =>
        Generate(connectionString, outputPath, targetNamespace, contextName, publicContext: true, splitModels: true,
            include: include, clrType: clrType, converterType: converterType);

    private static void Generate(string connectionString, string outputPath, string targetNamespace, string contextName, bool publicContext, bool splitModels,
        Func<string, bool>? include = null, Func<string, string>? renameEntity = null,
        Func<string, string, string>? renameProperty = null, Func<string, string, string?>? clrType = null,
        string? selectedSchema = null, Func<string, bool>? includeSchema = null,
        Func<string, string, string?>? converterType = null)
    {
        var destination = Path.GetFullPath(outputPath);
        if (!destination.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Output must be a C# source file.", nameof(outputPath));

        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        using var context = new PostgresDataContext(connection, new DataContextBuilder().UseQuotedIdentifiers());
        using var transaction = connection.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        ((ITransactionManager)context).UseTransaction(transaction);
        var catalog = new PostgreSqlRepositoryContext(context);
        var namespaces = catalog.PgNamespace.ToList().ToDictionary(row => row.Oid, row => row.Nspname);
        var classes = context.From<PgRelation>()
            .Select(row => new PgClass
            {
                Oid = row.Oid,
                Relnamespace = row.Namespace,
                Relname = row.Name,
                Relkind = row.Kind
            })
            .ToList();
        var objects = classes
            .Where(row => row.Relkind is 'r' or 'p' or 'f' or 'v' or 'm')
            .Select(row => (Row: row, Schema: namespaces[row.Relnamespace]))
            .Where(item => item.Schema is not ("pg_catalog" or "information_schema") &&
                !item.Schema.StartsWith("pg_toast", StringComparison.Ordinal) &&
                !item.Schema.StartsWith("pg_temp_", StringComparison.Ordinal))
            .Where(item => include?.Invoke(item.Row.Relname) ?? true)
            .Where(item => selectedSchema is null || item.Schema == selectedSchema)
            .Where(item => includeSchema?.Invoke(item.Schema) ?? true)
            .OrderBy(item => Encoding.UTF8.GetBytes(item.Schema), ByteOrder)
            .ThenBy(item => Encoding.UTF8.GetBytes(item.Row.Relname), ByteOrder);
        var columns = catalog.PgAttribute.Where(row => row.Attnum > 0 && !row.Attisdropped).ToList()
            .ToLookup(row => row.Attrelid);
        var types = catalog.PgType.ToList().ToDictionary(row => row.Oid);
        var keys = catalog.PgIndex.Where(row => row.Indisprimary).ToList().ToDictionary(row => row.Indrelid);
        transaction.Commit();
        var rows = from item in objects
                   from field in columns[item.Row.Oid].OrderBy(field => field.Attnum).DefaultIfEmpty()
                   select (item.Row, item.Schema, Field: field);
        var source = new StringBuilder($"// <auto-generated/>\n#nullable enable\nnamespace {targetNamespace};\n");
        var visibility = publicContext ? "public" : "internal";
        uint? previous = null;
        var objectNumber = 0;
        var columnNumber = 0;
        var mappings = new List<string>();
        var usedMappings = new HashSet<string>(StringComparer.Ordinal) { contextName, "Repository" };
        var usedProperties = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (row, schema, field) in rows)
        {
            var id = row.Oid;
            var name = row.Relname;
            if (id != previous)
            {
                if (previous.HasValue)
                    source.Append("}\n");
                previous = id;
                columnNumber = 0;
                var mapping = publicContext
                    ? RepositoryContextSource.Identifier(renameEntity?.Invoke(name) ?? name, "Entity", usedMappings)
                    : FormattableString.Invariant($"Object{++objectNumber}");
                mappings.Add(mapping);
                usedProperties.Clear();
                usedProperties.Add(mapping);
                source.Append(CultureInfo.InvariantCulture,
                    $"\n[global::System.ComponentModel.DataAnnotations.Schema.Table({Literal(name)}, Schema = {Literal(schema)})]\n{visibility} class {mapping}\n{{\n");
            }

            if (field is null)
                continue;

            var column = field.Attname;
            var native = types[field.Atttypid];
            var builtIn = namespaces[native.Typnamespace] == "pg_catalog" ? native.Typname : null;
            var declaration = FormatDeclaration(native.Typname, builtIn, field.Atttypmod);
            var type = clrType?.Invoke(column, declaration) ?? (builtIn switch
            {
                "bool" => "bool",
                "int2" => "short",
                "int4" => "int",
                "int8" => "long",
                "float4" => "float",
                "float8" => "double",
                "numeric" => "decimal",
                "text" or "varchar" or "bpchar" => "string",
                "bytea" => "byte[]",
                "uuid" => "global::System.Guid",
                "timestamp" => "global::System.DateTime",
                "inet" => "global::System.Net.IPAddress",
                "json" or "jsonb" => "global::System.Text.Json.JsonDocument",
                "_varchar" or "_text" => "string[]",
                "_int4" => "int[]",
                "_int8" => "long[]",
                "_float8" => "double[]",
                _ => throw new InvalidDataException(
                    $"PostgreSQL object {Literal(schema)}.{Literal(name)}, column {Literal(column)}: unsupported schema type {Literal(declaration)}.")
            });

            var notNull = field.Attnotnull;
            var suffix = notNull ? "" : "?";
            var initializer = notNull && type is ("string" or "byte[]" or "string[]" or "int[]" or "long[]" or "double[]" or "global::System.Net.IPAddress" or "global::System.Text.Json.JsonDocument") ? " = null!;" : "";
            if (row.Relkind is 'r' or 'p' or 'f' && keys.TryGetValue(id, out var key) &&
                key.Indkey.AsSpan(0, key.Indnkeyatts).Contains(field.Attnum))
                source.Append("    [global::System.ComponentModel.DataAnnotations.Key]\n");
            var property = publicContext
                ? RepositoryContextSource.Identifier(renameProperty?.Invoke(name, column) ?? column, "Field", usedProperties)
                : FormattableString.Invariant($"Column{++columnNumber}");
            if (converterType?.Invoke(column, declaration) is { } converter)
                source.Append(CultureInfo.InvariantCulture, $"    [global::NextORM.Core.ValueConverter(typeof({converter}))]\n");
            // Keep passing "numeric" to existing overrides, but preserve modifiers in the generated model.
            var columnDeclaration = builtIn == "numeric" && field.Atttypmod >= 4
                ? FormatNumericDeclaration(field.Atttypmod)
                : declaration;
            source.Append(CultureInfo.InvariantCulture,
                $"    [global::System.ComponentModel.DataAnnotations.Schema.Column({Literal(column)}, TypeName = {Literal(columnDeclaration)})]\n    public {type}{suffix} {property} {{ get; set; }}{initializer}\n");
        }

        if (previous.HasValue)
            source.Append("}\n");

        // An unsupported declaration fails before opening any output file.
        RepositoryContextSource.Append(source, contextName, mappings, publicContext);
        if (splitModels)
        {
            RepositoryContextFiles.Split(source.ToString(), destination);
            return;
        }
        RepositoryContextFiles.WriteAtomically(destination, source);
    }

    private static readonly IComparer<byte[]> ByteOrder = Comparer<byte[]>.Create(
        (left, right) => left.AsSpan().SequenceCompareTo(right));

    private static string FormatDeclaration(string name, string? builtIn, int modifier) => builtIn switch
    {
        "bool" => "boolean",
        "int2" => "smallint",
        "int4" => "integer",
        "int8" => "bigint",
        "float4" => "real",
        "float8" => "double precision",
        "timestamp" => "timestamp without time zone",
        "_varchar" => "character varying[]",
        "_text" => "text[]",
        "_int4" => "integer[]",
        "_int8" => "bigint[]",
        "_float8" => "double precision[]",
        "varchar" when modifier >= 4 => FormattableString.Invariant($"character varying({modifier - 4})"),
        "varchar" => "character varying",
        "bpchar" when modifier >= 4 => FormattableString.Invariant($"character({modifier - 4})"),
        _ => name
    };

    private static string FormatNumericDeclaration(int modifier)
    {
        var packed = modifier - 4;
        var precision = packed >> 16;
        // The low 11 bits contain the scale as a signed integer.
        var scale = ((packed & 0x7ff) ^ 0x400) - 0x400;
        return FormattableString.Invariant($"numeric({precision},{scale})");
    }

    private static string Literal(string text)
    {
        var result = new StringBuilder("\"");
        foreach (var character in text)
        {
            if (character is >= ' ' and <= '~' and not '"' and not '\\')
                result.Append(character);
            else
                result.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
        }
        return result.Append('"').ToString();
    }
}
