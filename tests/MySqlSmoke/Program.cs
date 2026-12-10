using Nextorm.Generators.MySql;

if (args.Length != 1)
    throw new ArgumentException("Supply one generated C# output path.");

// Synthetic MySQL catalog descriptions, not table data.
MySqlColumn[] columns = [new("label\"line", "varchar(40)", true), new("id", "bigint unsigned", false)];
MySqlSchemaGenerator.Generate("fixture", "ordinary", columns, "id", args[0]);
var source = File.ReadAllText(args[0]);
var label = source.IndexOf("Column(\"label\\u0022line\", TypeName = \"varchar(40)\")", StringComparison.Ordinal);
var key = source.IndexOf("DataAnnotations.Key]", StringComparison.Ordinal);
var id = source.IndexOf("Column(\"id\", TypeName = \"bigint unsigned\")", StringComparison.Ordinal);
Require(source.Contains("Table(\"ordinary\", Schema = \"fixture\")", StringComparison.Ordinal), "table mapping");
Require(label >= 0 && key > label && id > key && source.LastIndexOf("DataAnnotations.Key]", StringComparison.Ordinal) == key,
    "exactly one annotation on the declared key, in catalog column order");
Require(source.Contains("public string? Column1", StringComparison.Ordinal) &&
    source.Contains("public ulong Column2", StringComparison.Ordinal), "column types and nullability");
Console.WriteLine("Case 1 complete: ordinary table, two columns and one declared key.");

var previous = File.ReadAllBytes(args[0]);
try
{
    MySqlSchemaGenerator.Generate("fixture", "ordinary", [..columns, new("cost", "decimal(65,30)", false)], "id", args[0]);
    throw new InvalidOperationException("Unsafe type was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""MySQL object "fixture"."ordinary", column "cost": unsupported schema type "decimal(65,30)".""",
        StringComparison.Ordinal))
{
    Require(previous.AsSpan().SequenceEqual(File.ReadAllBytes(args[0])), "previous output preserved");
}
Console.WriteLine("Case 2 complete: reason-specific refusal and byte-identical prior output.");

// Case 3 (issue #3): display width on an already-supported base type must not
// change the mapped CLR type or the declared nullability; the catalog
// declaration is preserved verbatim as the column TypeName.
MySqlColumn[] widthColumns =
[
    new("id", "int(11)", false),
    new("quantity", "int(11)", true),
    new("label", "text", false),
    new("big", "bigint(20)", false),
    new("big_unsigned", "bigint(20) unsigned", true),
    new("small", "smallint(6)", false),
    new("small_unsigned", "smallint(5) unsigned", false),
    new("int_unsigned", "int(10) unsigned", true),
];
MySqlSchemaGenerator.Generate("fixture", "scaffold_inventory", widthColumns, "id", args[0]);
var widthSource = File.ReadAllText(args[0]);
Require(widthSource.Contains("public int Column1", StringComparison.Ordinal) &&
    widthSource.Contains("public int? Column2", StringComparison.Ordinal) &&
    widthSource.Contains("public string Column3", StringComparison.Ordinal) &&
    widthSource.Contains("public long Column4", StringComparison.Ordinal) &&
    widthSource.Contains("public ulong? Column5", StringComparison.Ordinal) &&
    widthSource.Contains("public short Column6", StringComparison.Ordinal) &&
    widthSource.Contains("public ushort Column7", StringComparison.Ordinal) &&
    widthSource.Contains("public uint? Column8", StringComparison.Ordinal),
    "display width preserves the base type and declared nullability");
Require(widthSource.Contains("Column(\"id\", TypeName = \"int(11)\")", StringComparison.Ordinal) &&
    widthSource.Contains("Column(\"quantity\", TypeName = \"int(11)\")", StringComparison.Ordinal),
    "catalog declaration preserved as TypeName");
Console.WriteLine("Case 3 complete: display-width types map to their base types with declared nullability.");

// Case 4 (issue #3 boundary): stripping display width adds no new base type
// and does not treat significant precision as display width.
var widthPrevious = File.ReadAllBytes(args[0]);
foreach (var (columnName, declaration) in new[] { ("flag", "tinyint(4)"), ("stamp", "datetime(6)") })
{
    try
    {
        MySqlSchemaGenerator.Generate("fixture", "scaffold_inventory",
            [.. widthColumns, new(columnName, declaration, false)], "id", args[0]);
        throw new InvalidOperationException($"Unsafe type {declaration} was not refused.");
    }
    catch (InvalidDataException exception) when (
        exception.Message.Contains($"column \"{columnName}\": unsupported schema type \"{declaration}\"",
            StringComparison.Ordinal))
    {
        Require(widthPrevious.AsSpan().SequenceEqual(File.ReadAllBytes(args[0])), "previous output preserved");
    }
}
Console.WriteLine("Case 4 complete: unsupported base types and precision parameters remain refused.");
Console.WriteLine("Selected: 4; completed: 4; failed: 0; skipped: 0.");

static void Require(bool condition, string reason)
{
    if (!condition)
        throw new InvalidOperationException(reason);
}
