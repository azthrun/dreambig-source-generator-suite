# Collisions with Consumer members for DreamBig.Entities

## Goal

Implement #20: when the Consumer already has a member that the generator would emit, keep it and warn, or report an error when it cannot take the generated member's place.

## Done

- DBENT008 (warning, on the Entity, lists every skipped member) and DBENT009 (error, on the Consumer's member), each with a help page.
- A new pipeline step, `EntityParts`, puts an Entity, the Entity defaults and the members the Entity already has together into what is generated and reported.
- Tests through the existing harness; README section.
- F1 (review fixes): an obsolete Consumer member no longer gives warnings or errors in the generated code; the Entity's own explicit interface implementations are not generated again; `EntityAttribute` docs, DBENT008, DBENT009 and the README say what happens to a member the Entity already has. The Member group catalogue moved to `MemberGroup.From`, `EntitySource` only renders, and `EntityPart.Resolve` decides each member in a branch of its own.
- F2 (review fixes): the DBENT008 and DBENT009 descriptions, help pages and README rows now say that a member's type does not matter when the Entity implements the interface's member explicitly itself.
- Merged with Concurrency token (#18) and setter styles (#19) before landing on `feat/entities`: the diagnostics moved to DBENT008 and DBENT009, since #19 keeps DBENT007, and collisions with the Concurrency token are tested.

## Decisions

- `Virtual` and `SetterAccess` shape only the generated members; a member the Entity already has stays as it is, and the interface reaches it as before.
- The transform records every member name the Entity has, because the effective names also depend on the Entity defaults, which are a separate input. `EntityParts` keeps only what matters, so an edit that moves the Entity does not generate it again unless a diagnostic moves too.
- A same-type member that does not implement the interface by itself (private setter, field, non-public, nullable annotation that differs) still stands in: the interface gets an explicit implementation that forwards to it, as for a renamed member. `string` and `string?` are one type to C#, so that difference is no error.
- A same-type member that cannot be set (get-only, init-only, static, the property of a record parameter) and a member that is no property or field are errors under DBENT009 too, with a message of their own. The issue names only another type, but skipping these would give compiler errors in the generated code, against its "the output compiles".
- On an error only the interface is left out. The group's other members are still generated, so the Consumer's code that uses them gets no errors of its own.
- A Consumer member whose type does not exist is left to the compiler's error, as for a missing type in a setting.
- DBENT008 cannot be turned off with `#pragma`: the pipeline keeps locations as data, so the diagnostic has no syntax tree. Its page says to use `NoWarn`.
- The forwarder to an obsolete member is itself `[Obsolete]`. A `#pragma` would not cover `[Obsolete(error: true)]` (CS0619), while code in an obsolete member may use any other. Nothing new is reported, since callers bind to the interface's member.
- An interface member the Entity implements explicitly needs nothing from the generator, so a Consumer member of that name is only kept and listed in DBENT008, whatever its type. A generated member is still declared, but its docs do not say the interface reaches it.
- `IActorStamped<string>` and `IActorStamped<string?>` are one interface to C#, so an explicit implementation of either counts.

## Open follow-ups

- An Entity that lists `IActorStamped<string>` (no `?`) on its own base list gets the warning CS8645 there, and CS8766 in the generated file, because the generated part lists `IActorStamped<string?>`. Filed as #29.
- The search for inherited members stops at a base class that is an Entity; what a derived Entity gets there belongs to #21.
