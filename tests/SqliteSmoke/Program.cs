using Microsoft.Data.Sqlite;
using Nextorm.Generators.Sqlite;

var directory = Directory.CreateTempSubdirectory();
try
{
    var database = Path.Combine(directory.FullName, "sample.db");
    var output = Path.Combine(directory.FullName, "Mappings.cs");
    File.WriteAllText(Path.Combine(directory.FullName, "Nextorm.Extensions.SmokeFixture.csproj"), "<Project />");
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = database,
        Pooling = false
    }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE keyed(id INTEGER PRIMARY KEY);
        CREATE TABLE keyless(label TEXT NOT NULL, qty INTEGER, twice INTEGER GENERATED ALWAYS AS (qty * 2) VIRTUAL);
        CREATE VIEW readable AS SELECT label, twice FROM keyless;
        CREATE TABLE child_first(first_id INTEGER REFERENCES keyed(id));
        CREATE TABLE child_second(second_id INTEGER REFERENCES keyed);
        """;
    command.ExecuteNonQuery();
    SqliteSchemaGenerator.Generate(database, output);
    if (!File.ReadAllText(output).Contains("class SmokeFixtureRepositoryContext", StringComparison.Ordinal))
        throw new InvalidOperationException("Expected the context name to come from the project, not the database.");
    var source = File.ReadAllText(output);
    foreach (var token in new[] { "Table(\"keyed\")", "Table(\"keyless\")", "Table(\"readable\")",
             "Column(\"id\"", "Column(\"qty\"", "Column(\"twice\"", "Column(\"label\"" })
    {
        if (!source.Contains(token, StringComparison.Ordinal))
            throw new InvalidOperationException($"Missing mapping: {token}");
    }
    if (source.Split("DataAnnotations.Key]", StringSplitOptions.None).Length != 2)
        throw new InvalidOperationException("Expected exactly one key annotation.");
    if (source.Split("[global::NextORM.Core.Relationship(", StringSplitOptions.None).Length != 3 ||
        !source.Contains("ForeignKeys = new[] { nameof(FirstId) }", StringComparison.Ordinal) ||
        !source.Contains("ForeignKeys = new[] { nameof(SecondId) }, PrincipalKeys = new[] { nameof(global::Nextorm.Extensions.SmokeFixture.Keyed.Id) }", StringComparison.Ordinal))
        throw new InvalidOperationException("Expected one independent navigation for each foreign key.");
    Console.WriteLine("Completed case: table/view, generated column, keyless mapping and two foreign keys.");

    SqliteSchemaGenerator.Scaffold(database, output, "Customized", "TestContext", databaseVersion: null,
        include: table => table == "keyed",
        entityName: _ => "SelectedRow",
        propertyName: (_, _) => "RowId",
        clrType: (_, _) => "int");
    var modelsDirectory = Path.Join(directory.FullName, "Models");
    var models = Directory.GetFiles(modelsDirectory, "*.g.cs");
    if (models.Length != 1 || Path.GetFileName(models[0]) != "SelectedRow.g.cs" ||
        !File.ReadAllText(models[0]).Contains("public int? RowId", StringComparison.Ordinal) ||
        !File.ReadAllText(models[0]).Contains("Column(\"id\"", StringComparison.Ordinal))
        throw new InvalidOperationException("Scaffold customizations did not preserve the SQL mapping.");

    var unrelated = Path.Join(modelsDirectory, "OtherRow.g.cs");
    const string unrelatedSource = "// Generated for OtherContext.cs\n";
    File.WriteAllText(unrelated, unrelatedSource);
    SqliteSchemaGenerator.Scaffold(database, output, "Customized", "TestContext", databaseVersion: null,
        include: table => table == "keyed", entityName: _ => "RenamedRow", propertyName: null, clrType: null);
    if (File.Exists(models[0]) || !File.Exists(Path.Join(modelsDirectory, "RenamedRow.g.cs")) ||
        File.ReadAllText(unrelated) != unrelatedSource)
        throw new InvalidOperationException("Expected only stale models owned by this context to be removed.");

    command.CommandText = "CREATE TABLE scaffold_defaults(with_default INTEGER DEFAULT 7, explicit_null INTEGER DEFAULT NULL, plain INTEGER);";
    command.ExecuteNonQuery();
    SqliteSchemaGenerator.Generate(database, output);
    var defaultsSource = File.ReadAllText(output);
    var defaultCount = defaultsSource.Split("ColumnDefaultAttribute", StringSplitOptions.None).Length - 1;
    var sevenIndex = defaultsSource.IndexOf("[global::NextORM.Core.ColumnDefaultAttribute(\"7\")]", StringComparison.Ordinal);
    var nullIndex = defaultsSource.IndexOf("[global::NextORM.Core.ColumnDefaultAttribute(\"NULL\")]", StringComparison.Ordinal);
    var plainIndex = defaultsSource.IndexOf("Column(\"plain\"", StringComparison.Ordinal);
    var sevenOk = sevenIndex >= 0 && defaultsSource[sevenIndex..defaultsSource.IndexOf("WithDefault", sevenIndex)].Contains("Column(\"with_default\"", StringComparison.Ordinal);
    var nullOk = nullIndex >= 0 && defaultsSource[nullIndex..defaultsSource.IndexOf("ExplicitNull", nullIndex)].Contains("Column(\"explicit_null\"", StringComparison.Ordinal);
    var plainSegment = plainIndex < 0 ? "" : defaultsSource[plainIndex..defaultsSource.IndexOf("Plain", plainIndex, StringComparison.Ordinal)];
    if (!sevenOk || !nullOk || defaultCount != 2 || plainSegment.Contains("ColumnDefault", StringComparison.Ordinal))
        throw new InvalidOperationException("Expected DEFAULT 7 and explicit DEFAULT NULL propagated, and no default member for the column without one.");
    var defaultsMetadata = new global::NextORM.Core.EntityMetadataBuilder<ScaffoldDefaultsProbe>().AutoBuild();
    var defaultsByProperty = defaultsMetadata.Properties.ToDictionary(p => p.PropertyInfo.Name, p => p.DefaultExpression);
    if (defaultsByProperty["WithDefault"] != "7" || defaultsByProperty["ExplicitNull"] != "NULL" || defaultsByProperty["Plain"] is not null)
        throw new InvalidOperationException("Expected IPropertyMetadata.DefaultExpression \"7\"/\"NULL\"/absent for the released ColumnDefaultAttribute.");
    Console.WriteLine("Completed case: declared DEFAULT 7 and explicit DEFAULT NULL propagated; undeclared column carries no default member.");

    command.CommandText = "CREATE TABLE unknown_schema(ambiguous GEOMETRY);";
    command.ExecuteNonQuery();
    var previous = File.ReadAllBytes(output);
    try
    {
        SqliteSchemaGenerator.Generate(database, output);
        throw new InvalidOperationException("Unsupported declaration was not refused.");
    }
    catch (InvalidDataException exception) when (
        exception.Message.Contains("SQLite object \"unknown_schema\", column \"ambiguous\": unsupported schema type \"GEOMETRY\".",
            StringComparison.Ordinal))
    {
        if (!previous.AsSpan().SequenceEqual(File.ReadAllBytes(output)))
            throw new InvalidOperationException("A refusal changed the previous output.");
    }
    Console.WriteLine("Completed case: reason-specific refusal and byte-identical prior output.");
    Console.WriteLine("Selected: 3; completed: 3; failed: 0; skipped: 0.");
}
finally
{
    directory.Delete(recursive: true);
}

// Probe entity carrying the released attribute exactly as the generated
// scaffold_defaults mapping above is asserted to emit it; Core metadata
// reading (IPropertyMetadata.DefaultExpression) is asserted against it.
[global::System.ComponentModel.DataAnnotations.Schema.Table("scaffold_defaults")]
public class ScaffoldDefaultsProbe
{
    [global::NextORM.Core.ColumnDefaultAttribute("7")]
    [global::System.ComponentModel.DataAnnotations.Schema.Column("with_default", Order = 0, TypeName = "INTEGER")]
    public long? WithDefault { get; set; }
    [global::NextORM.Core.ColumnDefaultAttribute("NULL")]
    [global::System.ComponentModel.DataAnnotations.Schema.Column("explicit_null", Order = 1, TypeName = "INTEGER")]
    public long? ExplicitNull { get; set; }
    [global::System.ComponentModel.DataAnnotations.Schema.Column("plain", Order = 2, TypeName = "INTEGER")]
    public long? Plain { get; set; }
}
