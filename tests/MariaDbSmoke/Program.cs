using Nextorm.Generators.MariaDb;

if (args.Length != 1)
    throw new ArgumentException("Supply one generated C# output path.");

// Synthetic MariaDB catalog declarations, not table rows.
MariaDbColumn[] columns = [new("label\"line", "varchar(40)", true), new("id", "mediumint(8) unsigned", false)];
MariaDbSchemaGenerator.Generate("fixture", "ordinary", columns, "id", args[0]);
var source = File.ReadAllText(args[0]);
var label = source.IndexOf("Column(\"label\\u0022line\", TypeName = \"varchar(40)\")", StringComparison.Ordinal);
var key = source.IndexOf("DataAnnotations.Key]", StringComparison.Ordinal);
var id = source.IndexOf("Column(\"id\", TypeName = \"mediumint(8) unsigned\")", StringComparison.Ordinal);
Require(source.Contains("Table(\"ordinary\", Schema = \"fixture\")", StringComparison.Ordinal), "table mapping");
Require(label >= 0 && key > label && id > key && source.LastIndexOf("DataAnnotations.Key]", StringComparison.Ordinal) == key,
    "exactly one annotation on the declared key, in catalog column order");
Require(source.Contains("public string? Column1", StringComparison.Ordinal) &&
    source.Contains("public uint Column2", StringComparison.Ordinal), "column types and nullability");
Console.WriteLine("Case 1 complete: ordinary table, two columns and one declared key.");

var previous = File.ReadAllBytes(args[0]);
try
{
    MariaDbSchemaGenerator.Generate("fixture", "ordinary", [..columns, new("cost", "decimal(65,30)", false)], "id", args[0]);
    throw new InvalidOperationException("Unsafe type was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""MariaDB object "fixture"."ordinary", column "cost": unsupported schema type "decimal(65,30)".""",
        StringComparison.Ordinal))
{
    Require(previous.AsSpan().SequenceEqual(File.ReadAllBytes(args[0])), "previous output preserved");
}
Console.WriteLine("Case 2 complete: reason-specific refusal and byte-identical prior output.");

// Case 3 (issue #3): any display width on an already-supported base type maps
// to that base type, preserving the catalog declaration as TypeName.
MariaDbColumn[] widthColumns =
[
    new("id", "int(11)", false),
    new("quantity", "int(5)", true),
    new("label", "text", false),
    new("big", "bigint(20)", false),
    new("big_alt", "bigint(19)", false),
    new("big_unsigned", "bigint(20) unsigned", true),
    new("medium", "mediumint(9)", false),
    new("medium_unsigned", "mediumint(8) unsigned", true),
    new("int_unsigned", "int(10) unsigned", false),
];
MariaDbSchemaGenerator.Generate("fixture", "scaffold_inventory", widthColumns, "id", args[0]);
var widthSource = File.ReadAllText(args[0]);
Require(widthSource.Contains("public int Column1", StringComparison.Ordinal) &&
    widthSource.Contains("public int? Column2", StringComparison.Ordinal) &&
    widthSource.Contains("public string Column3", StringComparison.Ordinal) &&
    widthSource.Contains("public long Column4", StringComparison.Ordinal) &&
    widthSource.Contains("public long Column5", StringComparison.Ordinal) &&
    widthSource.Contains("public ulong? Column6", StringComparison.Ordinal) &&
    widthSource.Contains("public int Column7", StringComparison.Ordinal) &&
    widthSource.Contains("public uint? Column8", StringComparison.Ordinal) &&
    widthSource.Contains("public uint Column9", StringComparison.Ordinal),
    "display width preserves the base type and declared nullability");
Require(widthSource.Contains("Column(\"id\", TypeName = \"int(11)\")", StringComparison.Ordinal) &&
    widthSource.Contains("Column(\"quantity\", TypeName = \"int(5)\")", StringComparison.Ordinal),
    "catalog declaration preserved as TypeName");
Console.WriteLine("Case 3 complete: display-width types map to their base types with declared nullability.");

// Case 4 (issue #3 boundary): stripping display width adds no new base type.
var widthPrevious = File.ReadAllBytes(args[0]);
try
{
    MariaDbSchemaGenerator.Generate("fixture", "scaffold_inventory",
        [.. widthColumns, new("small", "smallint(6)", false)], "id", args[0]);
    throw new InvalidOperationException("Unsafe type smallint(6) was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""column "small": unsupported schema type "smallint(6)".""",
        StringComparison.Ordinal))
{
    Require(widthPrevious.AsSpan().SequenceEqual(File.ReadAllBytes(args[0])), "previous output preserved");
}
Console.WriteLine("Case 4 complete: an unsupported base type with display width remains refused.");
Console.WriteLine("Selected: 4; completed: 4; failed: 0; skipped: 0.");

static void Require(bool condition, string reason)
{
    if (!condition)
        throw new InvalidOperationException(reason);
}
