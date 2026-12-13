# DBENT005: TimestampType must be DateTimeOffset or DateTime

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An `[Entity]` or the `[assembly: EntityDefaults]` sets `TimestampType` to something other than `typeof(DateTimeOffset)` or `typeof(DateTime)`. The error is on the `TimestampType` argument.

The message names where the setting is:

- An Entity: "The Entity 'Order' has TimestampType 'long', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types".
- The Entity defaults: "The Entity defaults have TimestampType 'long', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types".

## Rule description

`TimestampType` is the type of `CreatedAt`, and `UpdatedAt` and `DeletedAt` are its nullable form. DreamBig.Entities supports `System.DateTimeOffset` (the default) and `System.DateTime`. Any other type is an error, including `DateOnly`, `long`, a type of your own named `DateTime`, and the nullable `DateTime?`. The setting is checked even when `UseTimestamps` and `UseSoftDelete` are `false`.

Until this is fixed, nothing is generated for:

- the Entity with the error, when it is on an `[Entity]`;
- every Entity that does not set `TimestampType` itself, when it is on the Entity defaults.

Other Entities are not affected.

## How to fix

Use one of the two supported types, or remove `TimestampType`: an Entity then gets the type from the Entity defaults, or `DateTimeOffset` if they set none. Do not make the type nullable yourself: `UpdatedAt` and `DeletedAt` already are.

```csharp
[Entity(TimestampType = typeof(DateTime))]
public partial class Order
{
    public decimal Total { get; set; }
}
```

If you need another type, such as Unix time in a `long`, switch Timestamps off with `UseTimestamps = false`, leave Soft delete off, and declare those members yourself.
