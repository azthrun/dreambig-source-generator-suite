# Missing type on a member from a referenced assembly

## Goal

Triage and implement #30: an Entity lost a Member group's interface without any report when it inherited a colliding member whose type is in an assembly the project does not reference.

## Done

- Reproduced with a test first; it also hit `IActorStamped`, `IHasId` (and with it Id equality), fields, and missing types nested in another type.
- Such a member now gives DBENT009 on the Entity's name. The DBENT009 page says so.
- DBENT009 for a member of a project reference is on the Entity's name too. In an IDE it was placed in the referenced project's source.
- F1 (review fix): a library's member whose type is missing because the project wrote it in the base class (`Dog : ThatBase<Missing>`) is left to the compiler again, without a misleading DBENT009.
- F2 (review fix): no DBENT009 when the setting that decides the generated member's type has a missing type too; it compared the inherited member with the fallback type. The tests now assert the path and position of DBENT009.
- F3 (review fix): DBENT009 is left out only when the setting and the inherited member have the same missing type. With a setting type that another generator emits, F2 reported nothing at all: the type is missing to this generator, but not to the compiler.

## Decisions

- The existing DBENT009 message is used, not a new ID or wording: the outcome is the same as with the reference added, which would not fix the mismatch (decided by the maintainer in triage).
- A missing type is left to the compiler for a member of the project's own assembly, and for a library's member when the base class the project's last class names has a missing type. A library member with a missing type of its own is then reported only once that base class is fixed; the build already fails. The test for a member is the containing assembly, not whether there is a source location, because a member of a project reference has one in an IDE.
- When the missing type is also the generated member's (an `ActorType` inherited from a base Entity), the member stands in and the compiler reports CS0400 and a follow-on CS0738. No diagnostic of our own is added.
- A missing type that a library wrote in its own base class (`Mid : ThatBase<Staff.Who>`, `Dog : Mid`) gives DBENT009 next to the compiler's CS0012. Both are kept: CS0012 asks for the reference, which alone does not make the types match.
- The setting that decides can be a base Entity's, such as its `ActorType` for a `DeletedBy` that only the derived Entity gets. A missing type in any other setting does not hide DBENT009. The check is in the comparison and uses `DeclaredSettings.Unusable`; how settings resolve is unchanged.
- Missing types are compared by simple name and arity, also those in arrays, type arguments and containing types: an unresolved `typeof(Who)` under `using Staff;` has no namespace. Accepted limit: when another generator emits a type with the same simple name as the library's missing one, nothing is reported. A setting that is unusable for another reason, such as `ActorType = 5`, has no missing type and does not hide DBENT009.
- Abandoned: telling a type missing in source from a missing reference by the missing symbol's `ContainingAssembly`. An unresolved name in source can have the project, null or any referenced assembly there (`Lib.Missing` has the library), so it looks the same as a missing reference.

## Open follow-ups

- None.
