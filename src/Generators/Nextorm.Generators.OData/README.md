# Nextorm.Generators.OData

Generates C# models from OData XML metadata.

## Usage

```csharp
using Nextorm.Generators.OData;

using var metadata = File.OpenRead("$metadata.xml");
var source = ODataModelGenerator.Generate(metadata, "MyApp.Models");
File.WriteAllText("Generated/Models.cs", source);
```

The generated file contains the entity, complex, and enumeration types of the document
with nullable reference types enabled.
