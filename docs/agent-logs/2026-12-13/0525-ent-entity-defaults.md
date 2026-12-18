# Entity defaults for DreamBig.Entities

## Goal

Implement #15: let a Consumer set any `[Entity]` setting once for the whole assembly with `[assembly: EntityDefaults(...)]`, with a value on `[Entity]` overriding it.

## Done

- `EntityDefaultsAttribute` with the six settings of `[Entity]`; a test compares the two attributes, so a later setting cannot be added to only one.
- `DeclaredSettings` holds what one attribute sets, null for what it does not; `EntitySettings.Resolve` merges Entity, Entity defaults and built-in defaults when the source is emitted.
- The Entity defaults are read by `ForAttributeWithMetadataName` on the compilation unit, in two tracked steps of their own (each declaration, then the assembly's one set).
- DBENT005 also covers the Entity defaults, with a message of its own.
- Tests through the existing harness; README section, XML docs, DBENT005 page.
- F1 (review fixes): the interface docs say that the Entity overrides the Entity defaults, comments corrected, and the regeneration test also asserts clean output.

## Decisions

- A second `EntityDefaults` is prevented by `AllowMultiple = false` (CS0579, also across files), so there is no Product diagnostic. Until it is removed the first one counts, so the Consumer sees only that error.
- A wrong `TimestampType` on the Entity defaults is reported once, there, not on each Entity. Entities that would use it generate nothing, as for DBENT005 on an Entity; those with a `TimestampType` of their own still generate.
- The attributes do not share a base class, although their settings are the same: it would be one more public type Consumers have no use for.
- The merge happens in the output step, not in a model step of its own: both inputs are cached, and only an edit to the Entity defaults renders every Entity again.

## Open follow-ups

- The Entity hierarchy ticket has to resolve a base Entity's settings with the Entity defaults too; for a base in another assembly those are that assembly's.
