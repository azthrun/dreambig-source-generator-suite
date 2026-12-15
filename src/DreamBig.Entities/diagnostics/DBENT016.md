# DBENT016: A generated member cannot have the name from a Name template

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A generated member gets a name that is a valid C# identifier, but one that this Entity cannot give it. The message names the Entity, the name, the Name template that gives it and what it clashes with: "The Entity 'Order' cannot have a member named 'Stamp' from CreatedAtName and UpdatedAtName, because two members cannot have one name; use a Name template to choose another name".

```csharp
[Entity(CreatedAtName = "Stamp", UpdatedAtName = "Stamp")] // DBENT016: two members named Stamp
public partial class Order;

[Entity] // DBENT016: Id is the Entity's own name
public partial class Id;
```

## Rule description

The name of a generated member cannot be that of:

| What | Example |
| --- | --- |
| Another generated member | `CreatedAtName = "Stamp", UpdatedAtName = "Stamp"`, or `CreatedAtName = "UpdatedAt"` |
| The Entity itself | `IdName = "{Entity}"`, or the built-in `Id` on a class named `Id` |
| A type parameter of the Entity | `IdName = "TKey"` on `Order<TKey>`, or the built-in `Id` on `Order<Id>` |
| An accessor of another generated member | `IdName = "get_CreatedAt"`, `CreatedAtName = "set_Id"` |
| An accessor of a property, indexer or event the Entity declares | `IdName = "get_Total"` next to a property `Total` |
| `Clone`, on a record | `IdName = "Clone"` on a `record` |

Only the members that are generated count. There is no error when the Member group is off, when the Entity inherits it from a base Entity, or when the Entity already has the member. A member the Entity already has, or inherits, such as `GetType`, `Equals` or a record's `EqualityContract`, gives [DBENT008](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT008.md) or [DBENT009](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT009.md) instead. The names of containing types and of their type parameters, and the accessors of inherited members, are no problem.

The error is on the Name template argument of the `[Entity]`, if it sets the name. When the name comes from the Entity defaults or is the built-in one, the error is on the name of each Entity that cannot have it. Two members of one name are one error, on the argument of the member that comes later in the order of the settings, else on that of the earlier one, else on the Entity's name. For an accessor, the error is on the argument of the member named like the accessor.

Until this is fixed, nothing is generated for that Entity; others are not affected.

A template that does not give a valid C# identifier at all is [DBENT006](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT006.md).

## How to fix

Use a Name template to choose another name. When the name comes from the Entity defaults, the Entity can set its own:

```csharp
[Entity(CreatedAtName = "Created", UpdatedAtName = "Updated")]
public partial class Order;

[Entity(IdName = "Key")]
public partial class Id;
```
