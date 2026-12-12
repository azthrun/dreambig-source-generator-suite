# Opt-out flags and member types for DreamBig.Entities

## Goal

Implement #14: let a Consumer switch off the default Member groups (`UseId`, `UseTimestamps`, `UseActor`) and retype them (`IdType`, `TimestampType`, `ActorType`) on one Entity, with the interfaces following the chosen types.

## Done

- `EntityAttribute` has the six settings with Consumer-facing XML docs; the interfaces' docs now mention the opt-outs.
- The pipeline model carries an `EntitySettings` record: the rendered type per Member group, or null when the group is off. `EntitySource` builds its Member-group table from it. Output for a default Entity is unchanged (snapshot untouched).
- DBENT005, with a help page: `TimestampType` is neither `DateTimeOffset` nor `DateTime`, reported on the whole named argument.
- Tests through the existing harness, written test-first; README Settings section.
- F1 (fixes from the first review): `IntPtr`/`UIntPtr` render by full name, so they work in C# 8; a missing type nested in a setting's type counts as missing; the docs no longer claim that one hook reaches every Entity (default snapshot's remarks updated) or that `IdType`/`ActorType` take any type; setting names are constants; the C# 8 stamping test takes its expectations as data.

## Decisions

- Unset is told apart from an explicit value by the attribute's named arguments, not by nullable or sentinel properties, so the attribute keeps plain `bool` and `Type` properties. #15 (Entity defaults) can rely on the same.
- A reference-type Id is nullable: `IdType = typeof(string)` gives `string? Id` and `IHasId<string?>`. A non-nullable one would warn (CS8618) in the Consumer's build, and `= null!` would be an initialiser (ruled out by the spec) that also hides that an unsaved Entity has no Id.
- Actor members are always nullable, for value types too: `ActorType = typeof(Guid)` gives `Guid?` members and `IActorStamped<Guid?>`, as the #13 log anticipated. The ticket's "the same holds for the actor type and `IActorStamped<T>`" is read as the interface following the member type.
- DBENT005 is also reported when `UseTimestamps` is false: the argument is wrong either way, and Soft delete (#17) will use the type without Timestamps.
- A setting whose type does not exist, or is built from one that does not (`List<Missing>`), counts as unset, so the Consumer sees only the compiler's CS0246.
- With every group off, an empty part is generated rather than no file, so an Entity without problems always has exactly one generated file.
- `nint`/`nuint` are replaced in the display parts. Dropping the `UseSpecialTypes` display option was tried first and does not work: on .NET 7+ references Roslyn writes `nint` for `IntPtr` whatever the format.
- An unbound generic (`typeof(List<>)`) is not a missing type, although Roslyn models its omitted type arguments as error types; otherwise it would silently fall back to the default type.

## Open follow-ups

- `IdType`/`ActorType` given a type that no property can have (`typeof(void)`, an open generic, a static class, a `ref struct`) or one less accessible than the Entity gives compiler errors inside the generated part, not a Product diagnostic. Not in the spec's diagnostic list; filed as #27.
