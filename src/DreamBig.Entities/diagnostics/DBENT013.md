# DBENT013: Id equality needs the Identity Member group

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`UseIdEquality` is `true` for an Entity that has no Id, because `UseId` is `false`. Either setting can come from the Entity defaults. The error is on the `UseIdEquality` argument, or on the Entity's name when that setting comes from the Entity defaults: "The Entity 'OrderTag' has Id equality but no Id to compare; set UseId to true for it, or UseIdEquality to false".

```csharp
[Entity(UseId = false, UseIdEquality = true)] // DBENT013
public partial class OrderTag;
```

## Rule description

Id equality compares two Entities by the `Id` from the Identity Member group. Without that group there is nothing to compare, also when the Entity has a key of its own under another name. The Entity's other members are still generated.

## How to fix

Do one of these:

- Remove `UseId = false`, so that the Entity gets an `Id`. When it comes from the Entity defaults, set `UseId = true` on the Entity instead. To use a key the Entity already has, give `Id` that type and name, such as `[Entity(UseIdEquality = true, IdType = typeof(long), IdName = "Number")]`. Your own member then takes the place of the generated one, with a warning ([DBENT008](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT008.md)).
- Switch Id equality off for the Entity, such as for a join table with a composite key, and write its equality yourself if it needs one:

  ```csharp
  [Entity(UseId = false, UseIdEquality = false)]
  public partial class OrderTag;
  ```
