# DBENT001: An Entity and its containing types must be partial

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A class or record class marked with `[Entity]` is not declared `partial`, or it is nested in a type that is not declared `partial`. The error is on the name of the type that lacks `partial`.

The message names the type to fix:

- The Entity itself: "The Entity 'Order' must be declared partial so DreamBig.Entities can add its members".
- A containing type: "Type 'Catalog' must be declared partial so DreamBig.Entities can add the members of the Entity 'Catalog.Product'".

## Rule description

DreamBig.Entities adds the Entity's members (`Id`, `CreatedAt`, `UpdatedAt`, `CreatedBy`, `UpdatedBy`) by generating another part of the type. A type can only have another part when it is declared `partial`, and a nested type's generated part has to re-declare every type that contains it, so those must be `partial` too. Nothing is generated for the Entity until this is fixed.

## How to fix

Add `partial` to the type named in the error.

```csharp
public partial class Catalog
{
    [Entity]
    public partial class Product
    {
        public string Name { get; set; } = "";
    }
}
```
