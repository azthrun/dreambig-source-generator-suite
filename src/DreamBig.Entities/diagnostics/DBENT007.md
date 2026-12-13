# DBENT007: SetterAccess Init needs C# 9 and IsExternalInit

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An `[Entity]` or the `[assembly: EntityDefaults]` sets `SetterAccess = SetterAccess.Init` in a project that cannot have `init` accessors. The error is on that argument.

The message names where the setting is and what the project lacks, one of these or both:

- "The Entity 'Order' has SetterAccess 'Init', which needs C# 9 or later (the project uses C# 8.0); add what is missing or choose another SetterAccess".
- "The Entity defaults have SetterAccess 'Init', which needs the type System.Runtime.CompilerServices.IsExternalInit (declare it in the project); add what is missing or choose another SetterAccess".

## Rule description

With `SetterAccess.Init` the generated members have `init` accessors. The compiler accepts those only when:

- the project uses C# 9 or later;
- it can use the type `System.Runtime.CompilerServices.IsExternalInit`. .NET 5 and later have it; .NET Framework, .NET Standard and .NET Core 3.1 do not.

These do not count as having the type:

- An `internal` one in a library the project references.
- A `public` one in each of two or more libraries, when neither the project nor the framework has it: the compiler does not choose between them.
- One that another source generator adds, such as PolySharp: source generators cannot see each other's output.

Until this is fixed, nothing is generated for:

- the Entity with the error, when it is on an `[Entity]`;
- every Entity that does not set `SetterAccess` itself, when it is on the Entity defaults.

Other Entities are not affected.

## How to fix

Add what the message says is missing.

For the C# version, set it in the project file:

```xml
<LangVersion>9.0</LangVersion>
```

For the type, declare it once anywhere in the project:

```csharp
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
```

The compiler prefers the project's own type, so this also works when libraries have one. With PolySharp it is safe too: PolySharp does not generate a type that the project already declares. If another source generator adds the type anyway, the compiler reports a duplicate (CS0101); turn the type off in that generator.

Or choose another setter. With `SetterAccess.Private`, for example, only the Entity itself can set its members directly, and code that stamps it through the interfaces works the same:

```csharp
[Entity(SetterAccess = SetterAccess.Private)]
public partial class Order
{
    public decimal Total { get; set; }
}
```
