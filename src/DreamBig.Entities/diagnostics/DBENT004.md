# DBENT004: An Entity and its containing types must not be file-local

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A class or record class marked with `[Entity]` has the `file` modifier, or it is nested in a type that has it. The error is on the name of the type that has the `file` modifier.

The message names the type to fix:

- The Entity itself: "The Entity 'Order' is file-local, so DreamBig.Entities cannot add its members; remove the file modifier, for example by declaring it internal".
- A containing type: "Type 'Catalog' is file-local, so DreamBig.Entities cannot add the members of the Entity 'Catalog.Product'; remove the file modifier, for example by declaring it internal".

## Rule description

DreamBig.Entities adds the Entity's members (`Id`, `CreatedAt`, `UpdatedAt`, `CreatedBy`, `UpdatedBy`) by generating another part of the type in a file of its own. A type with the `file` modifier exists only in the file that declares it, so a part in another file would be a different type and the Entity would not get the members. The same holds for an Entity nested in a file-local type. Nothing is generated for the Entity until this is fixed; other Entities are not affected.

## How to fix

Remove `file` from every part of the type named in the error. Declare it `internal` to keep it out of your public API.

```csharp
[Entity]
internal partial class Order
{
    public decimal Total { get; set; }
}
```

If another type in the same namespace already has that name, rename one of them: without `file`, the names must be unique.
