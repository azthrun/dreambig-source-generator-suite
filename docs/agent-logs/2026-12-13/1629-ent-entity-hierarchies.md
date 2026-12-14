# Entity hierarchies for DreamBig.Entities

## Goal

Implement #21: an Entity that derives from another Entity, also one in a referenced assembly, gets only the Member groups its base lacks.

## Done

- The transform records every base Entity as data (`BaseEntity`); `InheritedGroups` adds up what they have, and `EntityPart.Resolve` leaves those groups out.
- DBENT010 (error, conflicting type or name) and DBENT011 (warning, opt-out without effect), each on the attribute argument and with a help page.
- Tests through the existing harness, which can now build a library from source; snapshot 5; README section.
- F1 (review fixes): a base Entity's own member that the derived one cannot access no longer counts as generated; a base setting that is invalid or names a missing type counts as not set and gives no DBENT010; types are compared by an identity made from the symbol; docs say "from or through" a base Entity for DBENT008.
- F2 (review fixes): `ActorType` `int` and `int?` no longer conflict; a base setting in a referenced assembly keeps a type the project cannot see, instead of silently becoming the built-in; the DBENT010 test asserts the path and help page; the "identity" of a type is now its comparison key, since Identity is a Member group.
- F3 (review fix): a missing type in the global namespace, also inside another type, is written with `global::`, which Roslyn leaves out; before, a type of the project with the same name silently took its place.
- `GLOSSARY.md` defines Base Entity, which the docs and diagnostics use.

## Decisions

- What a base Entity has is worked out from its `[Entity]` and the Entity defaults of its own assembly, not from its members. Generated members of the same project are invisible to the generator, so reading members would need a second way for referenced assemblies.
- Only settings on the derived `[Entity]` itself are reported. Entity defaults that differ (the base Entity is in another assembly) just do not reach the inherited groups: the Consumer could not fix that except by repeating the base's settings on every Entity.
- A Member group the base switches off is generated on the derived Entity unless it opts out too, as the issue says ("only the Member groups its base lacks").
- `{Entity}` is filled in before names are compared, so the same template on both Entities is a conflict when written on the derived one. The Entity wants `DogId` and has `AnimalId`.
- A derived Entity that adds Soft delete or Timestamps uses the base's timestamp and actor types, so one hierarchy has one of each.
- After DBENT010 the groups the base lacks are still generated, so code using them gets no errors of its own.
- The search for existing members (#20) no longer stops at a base Entity: a member there with the name of one of a lacking group would be hidden (CS0108). It stands in without DBENT008, and is DBENT009 if it cannot. Members generated for a base in the same project are added from its settings, except where a member the derived Entity cannot access took their place. For a referenced assembly nothing is added: its generated members are public, so they are found as real ones, and the compiler does not load its private members to check against.
- A base setting that is invalid, or names a missing type in the same project, is not also reported as a conflict. It counts as not set, so the base's Member group has the next value (Entity defaults, built-in) and the derived Entity's part compiles.
- A missing type on a base Entity in a referenced assembly is a missing reference, which the compiler does not report by itself. The type is kept as a normal setting, so the compiler reports it (CS0400) on a generated member that needs it, and only then. A different type on the derived Entity is a real conflict, so it is DBENT010.
- Types are compared by `DocumentationCommentId.CreateReferenceId` (in the Roslyn floor, ADR 0003), kept in the models beside the text to emit. It leaves out nullable annotations of reference types and tuple element names, which attributes in a referenced assembly do not have, but keeps `Nullable<T>`. Comparing the emitted text without every `?` mixed up `List<int?>` and `List<int>`. For `ActorType`, whose members are always nullable, the outer `Nullable<T>` is left out too.

## Open follow-ups

- A member inherited from a referenced assembly whose type the project cannot see costs the interface without a report. It predates this work: filed as #30.
- Id equality only on the root Entity of a hierarchy belongs to the Id equality ticket.
