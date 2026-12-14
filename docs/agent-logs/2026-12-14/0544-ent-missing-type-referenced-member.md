# Missing type on a member from a referenced assembly

## Goal

Triage and implement #30: an Entity lost a Member group's interface without any report when it inherited a colliding member whose type is in an assembly the project does not reference.

## Done

- Reproduced with a test first; it also hit `IActorStamped`, `IHasId` (and with it Id equality), fields, and missing types nested in another type.
- Such a member now gives DBENT009 on the Entity's name. The DBENT009 page says so.
- DBENT009 for a member of a project reference is on the Entity's name too. In an IDE it was placed in the referenced project's source.

## Decisions

- The existing DBENT009 message is used, not a new ID or wording: the outcome is the same as with the reference added, which would not fix the mismatch (decided by the maintainer in triage).
- A missing type is left to the compiler only for a member of the project's own assembly. The test is the containing assembly, not whether there is a source location, because a member of a project reference has one in an IDE.
- When the missing type is also the generated member's (an `ActorType` inherited from a base Entity), the member stands in and the compiler reports CS0400 and a follow-on CS0738. No diagnostic of our own is added.

## Open follow-ups

- None.
