using System.Globalization;
using System.Text;
using MySqlConnector;
using Nextorm.Extensions.MySql;
using NextORM.Core;
using NextORM.MariaDb;
using NextORM.MySql;

namespace Nextorm.Generators.MySql;

public sealed record MySqlColumn(string Name, string Declaration, bool IsNullable);
public sealed record MySqlTable(string Name, IReadOnlyList<MySqlColumn> Columns, IReadOnlyList<string> PrimaryKey);

public static class MySqlSchemaGenerator
{
    public static void Scaffold(string connectionString, string schema, string outputPath,
        string targetNamespace, string contextName) =>
        Scaffold(connectionString, schema, outputPath, targetNamespace, contextName, null, null, null, null);

    public static void Scaffold(string connectionString, string schema, string outputPath,
        string targetNamespace, string contextName, global::Nextorm.Scaffold.IScaffoldInterceptor interceptor, bool singleFile = false) =>
        Scaffold(connectionString, schema, outputPath, targetNamespace, contextName,
            interceptor.IncludeObject, interceptor.GetEntityName, interceptor.GetPropertyName, interceptor.GetClrType, singleFile);

    public static void Scaffold(string connectionString, string schema, string outputPath,
        string targetNamespace, string contextName, Func<string, bool>? include, Func<string, string>? entityName,
        Func<string, string, string>? propertyName, Func<string, string, string?>? clrType, bool singleFile = false) =>
        ScaffoldLive(connectionString, schema, outputPath, targetNamespace, contextName, include, entityName,
            propertyName, clrType, singleFile, mariaDb: false);

    public static void ScaffoldMariaDb(string connectionString, string schema, string outputPath,
        string targetNamespace, string contextName, global::Nextorm.Scaffold.IScaffoldInterceptor interceptor,
        bool singleFile = false) =>
        ScaffoldLive(connectionString, schema, outputPath, targetNamespace, contextName, interceptor.IncludeObject,
            interceptor.GetEntityName, interceptor.GetPropertyName, interceptor.GetClrType, singleFile, mariaDb: true);

    private static void ScaffoldLive(string connectionString, string schema, string outputPath,
        string targetNamespace, string contextName, Func<string, bool>? include, Func<string, string>? entityName,
        Func<string, string, string>? propertyName, Func<string, string, string?>? clrType, bool singleFile, bool mariaDb)
    {
        using var connection = new MySqlConnection(connectionString);
        connection.Open();
        if (connection.ServerVersion.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) != mariaDb)
            throw new InvalidDataException(mariaDb
                ? "MariaDB scaffolding requires a MariaDB server."
                : "MySQL scaffolding requires a MySQL server.");
        connection.ChangeDatabase("information_schema");
        using DataContext context = mariaDb
            ? new MariaDbDataContext(connection, new DataContextBuilder().UseQuotedIdentifiers())
            : new MySqlDataContext(connection, new DataContextBuilder().UseQuotedIdentifiers());
        var kinds = mariaDb ? new[] { "BASE TABLE", "VIEW" } : ["BASE TABLE"];
        var rows = context.From<MySqlColumns>()
            .Join(context.From<MySqlTables>(), (column, table) =>
                column.Column1 == table.Column1 && column.Column2 == table.Column2)
            .LeftJoin(context.From<MySqlKeyColumnUsage>(), (row, key) =>
                row.Item1.Column1 == key.Column1 && row.Item1.Column2 == key.Column2 &&
                row.Item1.Column3 == key.Column3 && key.Column4 == "PRIMARY")
            .Where(row => row.Item1.Column1 == schema && kinds.Contains(row.Item2.Column3))
            .Select(row => new CatalogColumn
            {
                Table = row.Item1.Column2!,
                Name = row.Item1.Column3!,
                Declaration = row.Item1.Column4!,
                Nullable = row.Item1.Column5!,
                Position = row.Item1.Column6,
                KeyPosition = row.Item3.Column5
            })
            .ToList();
        var byteOrder = Comparer<byte[]>.Create((left, right) => left.AsSpan().SequenceCompareTo(right));
        var tables = new Dictionary<string, (List<MySqlColumn> Columns, SortedDictionary<int, string> Keys)>(StringComparer.Ordinal);
        foreach (var row in rows.OrderBy(row => Encoding.UTF8.GetBytes(row.Table), byteOrder).ThenBy(row => row.Position))
        {
            if (!tables.TryGetValue(row.Table, out var mapping))
                tables.Add(row.Table, mapping = ([], []));
            mapping.Columns.Add(new(row.Name, row.Declaration, row.Nullable == "YES"));
            if (row.KeyPosition is int keyPosition)
                mapping.Keys.Add(keyPosition, row.Name);
        }
        GenerateTables(schema,
            tables.Select(pair => new MySqlTable(pair.Key, pair.Value.Columns, [.. pair.Value.Keys.Values])).ToArray(),
            outputPath, targetNamespace, contextName, !singleFile, include, entityName, propertyName, clrType);
    }

    private sealed class CatalogColumn
    {
        public string Table { get; init; } = "";
        public string Name { get; init; } = "";
        public string Declaration { get; init; } = "";
        public string Nullable { get; init; } = "";
        public int? Position { get; init; }
        public int? KeyPosition { get; init; }
    }

    // Columns are supplied in catalog ordinal order. A null key denotes a table with no declared key.
    public static void Generate(string schema, string table, IReadOnlyList<MySqlColumn> columns,
        string? primaryKeyColumn, string outputPath) =>
        GenerateMapping(schema, table, columns, primaryKeyColumn, outputPath, isView: false);

    internal static void GenerateViewMapping(string schema, string view, IReadOnlyList<MySqlColumn> columns,
        string outputPath) =>
        GenerateMapping(schema, view, columns, null, outputPath, isView: true);

    private static void GenerateMapping(string schema, string table, IReadOnlyList<MySqlColumn> columns,
        string? primaryKeyColumn, string outputPath, bool isView)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var destination = Path.GetFullPath(outputPath);
        if (!destination.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Output must be a C# source file.", nameof(outputPath));

        var source = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace MySqlDatabaseMappings;\n");
        var mappingName = isView ? "MappedView" : "MappedTable";
        AppendMapping(source, schema, table, columns, primaryKeyColumn is null ? [] : [primaryKeyColumn], mappingName, isView, false);
        RepositoryContextSource.Append(source, "MySqlRepositoryContext", [mappingName]);
        Publish(destination, source);
    }

    public static void GenerateTables(string schema, IReadOnlyList<MySqlTable> tables, string outputPath,
        string targetNamespace, string contextName) =>
        GenerateTables(schema, tables, outputPath, targetNamespace, contextName, splitModels: false);

    public static void Scaffold(string schema, IReadOnlyList<MySqlTable> tables, string outputPath,
        string targetNamespace, string contextName) =>
        GenerateTables(schema, tables, outputPath, targetNamespace, contextName, splitModels: true);

    public static void Scaffold(string schema, IReadOnlyList<MySqlTable> tables, string outputPath,
        string targetNamespace, string contextName, global::Nextorm.Scaffold.IScaffoldInterceptor interceptor, bool singleFile = false) =>
        GenerateTables(schema, tables, outputPath, targetNamespace, contextName, !singleFile,
            interceptor.IncludeObject, interceptor.GetEntityName, interceptor.GetPropertyName, interceptor.GetClrType);

    public static void Scaffold(string schema, IReadOnlyList<MySqlTable> tables, string outputPath,
        string targetNamespace, string contextName, Func<string, bool>? include, Func<string, string>? entityName,
        Func<string, string, string>? propertyName, Func<string, string, string?>? clrType) =>
        GenerateTables(schema, tables, outputPath, targetNamespace, contextName, true, include, entityName, propertyName, clrType);

    internal static void GenerateTables(string schema, IReadOnlyList<MySqlTable> tables, string outputPath,
        string targetNamespace, string contextName, bool splitModels, Func<string, bool>? include = null,
        Func<string, string>? renameEntity = null, Func<string, string, string>? renameProperty = null,
        Func<string, string, string?>? clrType = null)
    {
        if (tables.Count == 0)
            throw new InvalidDataException("No tables were found.");
        var source = new StringBuilder($"// <auto-generated/>\n#nullable enable\nnamespace {targetNamespace};\n");
        var names = new List<string>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal) { contextName, "Repository" };
        foreach (var table in tables.Where(table => include?.Invoke(table.Name) != false))
        {
            var name = RepositoryContextSource.Identifier(renameEntity?.Invoke(table.Name) ?? table.Name, "Entity", usedNames);
            AppendMapping(source, schema, table.Name, table.Columns, table.PrimaryKey, name, false, true, renameProperty, clrType);
            names.Add(name);
        }
        RepositoryContextSource.Append(source, contextName, names, publicContext: true);
        var destination = Path.GetFullPath(outputPath);
        if (splitModels)
            RepositoryContextFiles.Split(source.ToString(), destination);
        else
            Publish(destination, source);
    }

    private static void AppendMapping(StringBuilder source, string schema, string table, IReadOnlyList<MySqlColumn> columns,
        IReadOnlyList<string> primaryKey, string mappingName, bool isView, bool publicMapping,
        Func<string, string, string>? renameProperty = null, Func<string, string, string?>? clrType = null)
    {
        if (isView)
            source.Append("\n[global::System.ComponentModel.Description(\"MySQL VIEW\")]");
        var visibility = publicMapping ? "public" : "internal";
        var schemaArgument = publicMapping ? "" : $", Schema = {Literal(schema)}";
        source.Append(CultureInfo.InvariantCulture,
            $"\n[global::System.ComponentModel.DataAnnotations.Schema.Table({Literal(table)}{schemaArgument})]\n{visibility} class {mappingName}\n{{\n");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedProperties = new HashSet<string>(StringComparer.Ordinal) { mappingName };
        var remainingKeys = new HashSet<string>(primaryKey, StringComparer.OrdinalIgnoreCase);
        var ordinal = 0;
        foreach (var column in columns)
        {
            if (!names.Add(column.Name))
                throw new InvalidDataException($"MySQL object {Literal(schema)}.{Literal(table)}: duplicate column {Literal(column.Name)}.");

            var declaration = column.Declaration.Trim().ToLowerInvariant();
            var lookup = StripDisplayWidth(declaration);
            var type = clrType?.Invoke(column.Name, column.Declaration) ?? (lookup switch
            {
                "int" => "int",
                "int unsigned" => "uint",
                "bigint" => "long",
                "bigint unsigned" => "ulong",
                "smallint" => "short",
                "smallint unsigned" => "ushort",
                "text" or "tinytext" or "mediumtext" or "longtext" => "string",
                "datetime" => "global::System.DateTime",
                _ when IsVarchar(declaration) => "string",
                _ => throw new InvalidDataException(
                    $"MySQL object {Literal(schema)}.{Literal(table)}, column {Literal(column.Name)}: unsupported schema type {Literal(column.Declaration)}.")
            });
            if (remainingKeys.Remove(column.Name))
            {
                if (column.IsNullable)
                    throw new InvalidDataException($"MySQL object {Literal(schema)}.{Literal(table)}: primary key column {Literal(column.Name)} is nullable.");
                source.Append("    [global::System.ComponentModel.DataAnnotations.Key]\n");
            }

            var suffix = column.IsNullable ? "?" : "";
            var initializer = !column.IsNullable && type is "string" or "byte[]" ? " = null!;" : "";
            var property = publicMapping
                ? RepositoryContextSource.Identifier(renameProperty?.Invoke(table, column.Name) ?? column.Name, "Field", usedProperties)
                : FormattableString.Invariant($"Column{++ordinal}");
            source.Append(CultureInfo.InvariantCulture,
                $"    [global::System.ComponentModel.DataAnnotations.Schema.Column({Literal(column.Name)}, TypeName = {Literal(column.Declaration)})]\n    public {type}{suffix} {property} {{ get; set; }}{initializer}\n");
        }

        if (remainingKeys.Count > 0)
            throw new InvalidDataException($"MySQL object {Literal(schema)}.{Literal(table)}: primary key column {Literal(remainingKeys.First())} was not found.");
        source.Append("}\n");
    }

    private static void Publish(string destination, StringBuilder source)
    {
        // Validate the complete mapping before opening any destination or temporary file.
        RepositoryContextFiles.WriteAtomically(destination, source);
    }

    // Integer display width (int(11)) does not change the mapped type, so it is
    // removed before the supported-type lookup. Significant length/precision
    // parameters and unsupported base types are left for the lookup to reject.
    private static string StripDisplayWidth(string declaration)
    {
        var open = declaration.IndexOf('(');
        if (open < 0 || declaration[..open] is not ("int" or "bigint" or "smallint"))
            return declaration;
        var close = declaration.IndexOf(')', open);
        if (close < 0)
            return declaration;
        var width = declaration.AsSpan(open + 1, close - open - 1);
        if (width.IsEmpty)
            return declaration;
        foreach (var digit in width)
            if (!char.IsAsciiDigit(digit))
                return declaration;
        return declaration[..open] + declaration[(close + 1)..];
    }

    private static bool IsVarchar(string declaration) =>
        declaration.StartsWith("varchar(", StringComparison.Ordinal) && declaration.EndsWith(')') &&
        int.TryParse(declaration.AsSpan(8, declaration.Length - 9), NumberStyles.None,
            CultureInfo.InvariantCulture, out var length) && length is >= 1 and <= 65535;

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
