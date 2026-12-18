# DBENT006: A Name template must give a valid C# identifier

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An `[Entity]` or the `[assembly: EntityDefaults]` sets a Name template (`IdName`, `CreatedAtName`, `UpdatedAtName`, `CreatedByName`, `UpdatedByName`, `IsDeletedName`, `DeletedAtName`, `DeletedByName` or `ConcurrencyTokenName`) that is malformed or does not give a valid C# identifier. The error is on that argument.

The message names where the template is:

- An Entity: "The Entity 'Order' has IdName '{Name}Id', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{Entity}' for the Entity's name".
- The Entity defaults: "The Entity defaults have IdName '{Name}Id', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{Entity}' for the Entity's name".

## Rule description

A Name template is the name of a generated member. `{Entity}` in it stands for the Entity's name, and what that gives must be a C# identifier. These are errors:

| Template | Why |
| --- | --- |
| `"{Name}Id"`, `"{entity}Id"` | `{Entity}` is the only placeholder, and it is case-sensitive. |
| `"{Entity"`, `"{{Entity}}Id"` | A brace that is not part of `{Entity}`; there is no escape for one. |
| `"{Entity} Id"`, `"{Entity}-Id"` | A character that an identifier cannot have. |
| `"1{Entity}"` | An identifier cannot start with a digit. |
| `""`, `null` | There is no name. |
| `"@event"` | Write a C# keyword without the `@`: `"event"` is valid, and the generated code escapes it. |

The template is checked even when its Member group is off, for example `IdName` when `UseId` is `false`.

Until this is fixed, nothing is generated for:

- the Entity with the error, when it is on an `[Entity]`;
- every Entity that does not set the same template itself, when it is on the Entity defaults.

Other Entities are not affected.

A template that gives a valid identifier can still give a name that an Entity cannot use, such as the Entity's own name or that of another generated member. That is [DBENT016](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT016.md).

## How to fix

Correct the template, or remove it: an Entity then gets the name from the Entity defaults, or the built-in name if they set none.

```csharp
// OrderId instead of Id
[Entity(IdName = "{Entity}Id")]
public partial class Order
{
    public decimal Total { get; set; }
}
```
