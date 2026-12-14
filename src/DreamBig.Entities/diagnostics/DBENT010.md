# DBENT010: A setting conflicts with a Member group of the base Entity

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An Entity derives from another Entity, directly or through other classes, and its `[Entity]` sets a type or a Name template that differs from what a Member group of the base Entity already has. The error is on that argument: "The Entity 'Dog' sets IdType, which gives 'long', but its base Entity 'Animal' already has 'System.Guid'; remove IdType from 'Dog', or change it on 'Animal' instead".

```csharp
[Entity]
public partial class Animal;

[Entity(IdType = typeof(long))] // DBENT010: Dog inherits Guid Id
public partial class Dog : Animal;
```

## Rule description

A derived Entity inherits the Member groups of its base Entity, and inherited members cannot get another type or name. The same member would otherwise exist twice, with two values.

- What the base Entity has follows from its own `[Entity]`, then the Entity defaults of its assembly, then the built-in defaults.
- Names are compared after `{Entity}` is filled in. With `IdName = "{Entity}Id"` on both Entities above, `Dog` asks for `DogId`, but it inherits `AnimalId`.
- `TimestampType` belongs to Timestamps and Soft delete, and `ActorType` to Actor and `DeletedBy`. When the base Entity has one of the groups and the derived Entity adds another, both use the type of the base Entity.
- `ActorType = typeof(int)` and `ActorType = typeof(int?)` are the same setting, since the members are nullable either way.
- A setting with the value the base Entity already has is no error, and neither is a setting of a Member group the base Entity lacks.
- Only the settings on `[Entity]` itself count. Entity defaults that differ from what the base Entity has, such as those of another project, do not apply to the inherited groups and are not reported.

Until this is fixed, the members the Entity inherits stay as they are. The Member groups that the base Entity lacks are still generated.

## How to fix

Remove the setting from the derived Entity, or set it on the base Entity, where it applies to the whole hierarchy:

```csharp
[Entity(IdType = typeof(long))]
public partial class Animal;

[Entity]
public partial class Dog : Animal;
```

If only some Entities of the hierarchy should share the Member group, switch it off on the base Entity, such as `[Entity(UseId = false)]`. Each derived Entity then gets it with its own settings.
