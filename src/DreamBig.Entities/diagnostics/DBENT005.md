# DBENT005: TimestampType must be DateTimeOffset or DateTime

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An `[Entity]` sets `TimestampType` to something other than `typeof(DateTimeOffset)` or `typeof(DateTime)`. The error is on the `TimestampType` argument.

## Rule description

`TimestampType` is the type of `CreatedAt`, and `UpdatedAt` is its nullable form. DreamBig.Entities supports `System.DateTimeOffset` (the default) and `System.DateTime`. Any other type is an error, including `DateOnly`, `long`, a type of your own named `DateTime`, and the nullable `DateTime?`. The setting is checked even when `UseTimestamps` is `false`. Nothing is generated for the Entity until this is fixed; other Entities are not affected.

## How to fix

Use one of the two supported types, or remove `TimestampType` to get `DateTimeOffset`. Do not make the type nullable yourself: `UpdatedAt` already is.

```csharp
[Entity(TimestampType = typeof(DateTime))]
public partial class Order
{
    public decimal Total { get; set; }
}
```

If you need another type, such as Unix time in a `long`, switch the group off with `UseTimestamps = false` and declare those members yourself.
