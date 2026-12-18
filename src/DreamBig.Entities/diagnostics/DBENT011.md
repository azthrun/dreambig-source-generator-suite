# DBENT011: A setting on a derived Entity has no effect

| Property | Value |
| --- | --- |
| Severity | Warning |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An Entity derives from another Entity, directly or through other classes, and its `[Entity]` does one of these:

- It switches off a Member group that the base Entity has.
- It sets `UseIdEquality` to something else than the topmost Entity of the hierarchy has.

The warning is on that argument, for example: "The Entity 'Dog' sets UseActor to false, which has no effect because its base Entity 'Animal' has that Member group; remove UseActor from 'Dog', or set it to false on 'Animal' instead".

```csharp
[Entity]
public partial class Animal;

[Entity(UseActor = false)] // DBENT011: Dog inherits CreatedBy and UpdatedBy
public partial class Dog : Animal;

[Entity(UseIdEquality = true)] // DBENT011: Animal has no Id equality
public partial class Cat : Animal;
```

## Rule description

A derived Entity inherits all members and interfaces of its base Entity, and C# has no way to take them away. The setting does nothing. With Soft delete on the derived Entity, `UseActor = false` does not leave out `DeletedBy` either, because the Entity has Actor.

Id equality is generated only on the topmost Entity, so that every type in the hierarchy compares in the same way. A derived Entity can switch it neither on nor off.

Only a setting on `[Entity]` itself is reported, not one from the Entity defaults.

## How to fix

Remove the setting from the derived Entity. To switch Id equality on or off, set `UseIdEquality` on the topmost Entity, for the whole hierarchy. If the derived Entity should not have the Member group, switch it off on the base Entity instead. Every derived Entity that does not switch it off too then gets the group itself:

```csharp
[Entity(UseActor = false)]
public partial class Animal;

// No CreatedBy and UpdatedBy
[Entity(UseActor = false)]
public partial class Dog : Animal;

// With CreatedBy and UpdatedBy
[Entity]
public partial class Cat : Animal;
```
