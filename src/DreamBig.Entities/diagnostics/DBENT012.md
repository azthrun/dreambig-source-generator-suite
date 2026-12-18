# DBENT012: A record cannot have Id equality

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`UseIdEquality` is `true` for an Entity that is a record. The error is on that argument, or on the Entity's name when the setting comes from the Entity defaults: "The Entity 'Order' is a record, so it cannot have Id equality; set UseIdEquality to false for it, or declare it as a class".

```csharp
[Entity(UseIdEquality = true)] // DBENT012
public partial record Order(decimal Total);
```

## Rule description

A record has value equality: the compiler writes its `Equals`, `GetHashCode`, `==` and `!=`, and two records are equal when all their values are. Id equality would silently replace that, so DreamBig.Entities does not generate it on a record. The Entity's members are still generated.

## How to fix

Do one of these:

- Remove `UseIdEquality` from the record, and keep its value equality. If the setting comes from `[assembly: EntityDefaults]`, switch it off on the record:

  ```csharp
  [Entity(UseIdEquality = false)]
  public partial record Order(decimal Total);
  ```

- Declare the Entity as a class.
