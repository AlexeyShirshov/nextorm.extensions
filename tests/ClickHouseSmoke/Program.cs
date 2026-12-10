using Nextorm.Generators.ClickHouse;

if (args.Length != 1)
    throw new ArgumentException("Supply one generated C# output path.");

// Native catalog descriptions only. No service, connection, or row data.
ClickHouseColumn[] columns = [new("id", "UInt64"), new("delta", "Int32"), new("payload\"raw", "String")];
ClickHouseSchemaGenerator.GenerateFromCatalog("fixtures", "native", columns, args[0]);
var source = File.ReadAllText(args[0]);
Require(source.Contains("Table(\"native\", Schema = \"fixtures\")", StringComparison.Ordinal), "table mapping");
Require(source.Contains("Column(\"id\", TypeName = \"UInt64\")]\n    public ulong Column1", StringComparison.Ordinal), "UInt64 mapping");
Require(source.Contains("Column(\"delta\", TypeName = \"Int32\")]\n    public int Column2", StringComparison.Ordinal), "Int32 mapping");
Require(source.Contains("Column(\"payload\\u0022raw\", TypeName = \"String\")]\n    public byte[] Column3", StringComparison.Ordinal), "native String mapping");
Require(!source.Contains("DataAnnotations.Key]", StringComparison.Ordinal), "no inferred relational key");
Console.WriteLine("Case 1 complete: native integer and byte-preserving String mappings.");

var previous = File.ReadAllBytes(args[0]);
try
{
    ClickHouseSchemaGenerator.GenerateFromCatalog("fixtures", "native", [..columns, new("unsupported", "Array(Int32)")], args[0]);
    throw new InvalidOperationException("Unsupported type was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""ClickHouse object "fixtures"."native", column "unsupported": unsupported schema type "Array(Int32)".""",
        StringComparison.Ordinal))
{
    Require(previous.AsSpan().SequenceEqual(File.ReadAllBytes(args[0])), "previous output preserved");
}
Console.WriteLine("Case 2 complete: reason-specific refusal and byte-identical prior output.");
Console.WriteLine("Selected: 2; completed: 2; failed: 0; skipped: 0.");

var catalogPath = Path.ChangeExtension(args[0], ".catalog.cs");
ClickHouseCatalogObject table = new("fixtures", "native", false, columns);
ClickHouseCatalogObject view = new("fixtures", "projection", true, [new("total", "Int64"), new("code", "UInt8")]);
ClickHouseSchemaGenerator.GenerateFromCatalog([table, view], catalogPath);
var catalog = File.ReadAllText(catalogPath);
var boundary = catalog.IndexOf("[global::System.ComponentModel.Description(\"ClickHouse VIEW\")]", StringComparison.Ordinal);
Require(boundary >= 0, "view kind missing");
Require(catalog[..boundary].Contains("Table(\"native\", Schema = \"fixtures\")", StringComparison.Ordinal)
    && catalog[..boundary].Contains("public ulong Column1", StringComparison.Ordinal)
    && catalog[..boundary].Contains("public int Column2", StringComparison.Ordinal)
    && catalog[..boundary].Contains("public byte[] Column3", StringComparison.Ordinal), "complete table mapping");
Require(catalog[boundary..].Contains("Table(\"projection\", Schema = \"fixtures\")", StringComparison.Ordinal)
    && catalog[boundary..].Contains("Column(\"total\", TypeName = \"Int64\")", StringComparison.Ordinal)
    && catalog[boundary..].Contains("Column(\"code\", TypeName = \"UInt8\")", StringComparison.Ordinal)
    && !catalog.Contains("DataAnnotations.Key]", StringComparison.Ordinal), "complete keyless view and table");
Console.WriteLine("Case 3 complete: all columns across distinct keyless table and view mappings.");

var priorCatalog = File.ReadAllBytes(catalogPath);
try
{
    ClickHouseSchemaGenerator.GenerateFromCatalog([table, view with { Columns = [new("unsafe", "Array(Int32)")] }], catalogPath);
    throw new InvalidOperationException("Unsupported late-object type was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""ClickHouse object "fixtures"."projection", column "unsafe": unsupported schema type "Array(Int32)".""",
        StringComparison.Ordinal))
{
    Require(priorCatalog.AsSpan().SequenceEqual(File.ReadAllBytes(catalogPath)), "prior multi-object output preserved");
}
Console.WriteLine("Case 4 complete: late-object refusal preserves the complete previous output.");

var nullablePath = Path.ChangeExtension(args[0], ".nullable.cs");
ClickHouseSchemaGenerator.GenerateFromCatalog("main", "scaffold_inventory",
    [new("id", "Int32"), new("quantity", "Nullable(Int32)"), new("label", "String")], nullablePath);
var nullableSource = File.ReadAllText(nullablePath);
Require(nullableSource.Contains("Table(\"scaffold_inventory\", Schema = \"main\")", StringComparison.Ordinal), "ticket fixture table mapping");
Require(nullableSource.Contains("Column(\"id\", TypeName = \"Int32\")]\n    public int Column1", StringComparison.Ordinal), "ticket fixture Int32 mapping");
Require(nullableSource.Contains("Column(\"quantity\", TypeName = \"Nullable(Int32)\")]\n    public int? Column2", StringComparison.Ordinal), "ticket fixture Nullable(Int32) mapping");
Require(nullableSource.Contains("Column(\"label\", TypeName = \"String\")]\n    public byte[] Column3", StringComparison.Ordinal), "ticket fixture String mapping");
Require(!nullableSource.Contains("DataAnnotations.Key]", StringComparison.Ordinal), "ticket fixture has no inferred relational key");
Console.WriteLine("Case 5 complete: ticket fixture Nullable(Int32) preserves base int and nullable marker.");

var variantsPath = Path.ChangeExtension(args[0], ".nullable-variants.cs");
ClickHouseSchemaGenerator.GenerateFromCatalog("fixtures", "nullable_variants",
    [
        new("a", "Nullable(Int8)"), new("b", "Nullable(UInt8)"), new("c", "Nullable(Int16)"),
        new("d", "Nullable(UInt16)"), new("e", "Nullable(UInt32)"), new("f", "Nullable(Int64)"),
        new("g", "Nullable(UInt64)"), new("h", "Nullable(String)")
    ], variantsPath);
var variants = File.ReadAllText(variantsPath);
Require(variants.Contains("Column(\"a\", TypeName = \"Nullable(Int8)\")]\n    public sbyte? Column1", StringComparison.Ordinal), "Nullable(Int8) mapping");
Require(variants.Contains("Column(\"b\", TypeName = \"Nullable(UInt8)\")]\n    public byte? Column2", StringComparison.Ordinal), "Nullable(UInt8) mapping");
Require(variants.Contains("Column(\"c\", TypeName = \"Nullable(Int16)\")]\n    public short? Column3", StringComparison.Ordinal), "Nullable(Int16) mapping");
Require(variants.Contains("Column(\"d\", TypeName = \"Nullable(UInt16)\")]\n    public ushort? Column4", StringComparison.Ordinal), "Nullable(UInt16) mapping");
Require(variants.Contains("Column(\"e\", TypeName = \"Nullable(UInt32)\")]\n    public uint? Column5", StringComparison.Ordinal), "Nullable(UInt32) mapping");
Require(variants.Contains("Column(\"f\", TypeName = \"Nullable(Int64)\")]\n    public long? Column6", StringComparison.Ordinal), "Nullable(Int64) mapping");
Require(variants.Contains("Column(\"g\", TypeName = \"Nullable(UInt64)\")]\n    public ulong? Column7", StringComparison.Ordinal), "Nullable(UInt64) mapping");
Require(variants.Contains("Column(\"h\", TypeName = \"Nullable(String)\")]\n    public byte[]? Column8", StringComparison.Ordinal), "Nullable(String) mapping");
Console.WriteLine("Case 6 complete: Nullable(T) over every supported base type preserves base type and nullable marker.");

var priorVariants = File.ReadAllBytes(variantsPath);
try
{
    ClickHouseSchemaGenerator.GenerateFromCatalog("fixtures", "nullable_variants", [new("bad", "Nullable(Array(Int32))")], variantsPath);
    throw new InvalidOperationException("Nullable(Array(Int32)) was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""ClickHouse object "fixtures"."nullable_variants", column "bad": unsupported schema type "Nullable(Array(Int32))".""",
        StringComparison.Ordinal))
{
    Require(priorVariants.AsSpan().SequenceEqual(File.ReadAllBytes(variantsPath)), "Nullable(unsupported) refusal preserves prior output");
}
try
{
    ClickHouseSchemaGenerator.GenerateFromCatalog("fixtures", "nullable_variants", [new("nested", "Nullable(Nullable(Int32))")], variantsPath);
    throw new InvalidOperationException("Nullable(Nullable(Int32)) was not refused.");
}
catch (InvalidDataException exception) when (
    exception.Message.Contains("""ClickHouse object "fixtures"."nullable_variants", column "nested": unsupported schema type "Nullable(Nullable(Int32))".""",
        StringComparison.Ordinal))
{
    Require(priorVariants.AsSpan().SequenceEqual(File.ReadAllBytes(variantsPath)), "nested Nullable refusal preserves prior output");
}
Console.WriteLine("Case 7 complete: Nullable over unsupported or nested types is refused by reason and preserves prior output.");
Console.WriteLine("Total selected: 7; completed: 7; failed: 0; skipped: 0.");

static void Require(bool condition, string reason)
{
    if (!condition)
        throw new InvalidOperationException(reason);
}
