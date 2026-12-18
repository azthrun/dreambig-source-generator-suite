# An error for generated member names that the Entity cannot have

## Goal

Implement #28: a Name template could give a valid identifier that the generated part still cannot use (two members of one name, the Entity's own name, its type parameter, an accessor's name, `Clone` on a record), so the compiler errors appeared in the generated file.

## Done

- DBENT016, decided in `EntityPart.FindUnusableNames` over the members that are generated, in the order they are emitted. It joins DBENT015's "this Entity cannot have it" path: the problem is reported and nothing is generated for that Entity.
- `EntityTarget` carries the Entity's type parameter names and `OwnAccessors`: the accessors of the properties, indexers and events it declares itself, also those the compiler declares (positional record properties, `EqualityContract`).
- `MemberSpec.NameSetting` maps a member to its Name template setting, for the location and the message.
- Help page, `AnalyzerReleases.Unshipped.md`, links from DBENT006, the README and the `IdName` XML docs; the unpublished beta.1 notes now say `DBENT001` to `DBENT016`.

## Decisions

- One descriptor; the reason is a message argument, as DBENT015 does for access reasons. The message names the Name template setting(s), so a Consumer whose name comes from the built-in default (`class Id`) still sees which template to set.
- Only the Entity's own accessors count. The compiler accepts a member `get_Foo` beside an inherited `Foo` (checked), so inherited accessors would be false errors.
- Three or more members of one name: one error on each member after the first, each paired with the first.
- A member that is both a duplicate and, say, the Entity's name gets the more specific reason, so each member gets one error.

## F1: fixes from review R1

- `FindUnusableNames` no longer compares the reason text to decide whether a problem is a pair; the pair has its own branch.
- Tests: `AssertReportedAt` works out the line and column from an offset, shared by the DBENT009 and DBENT016 tests.
- Help page table header reworded.
- Not changed: one message for all sources of the name, since the issue asks it to say "use a Name template"; two members that both take the Entity's name still give one error each, since each member clashes on its own; an indexer is shown as `this[]` also with `[IndexerName]`, which still names it.

## Review

R2 (full review) found nothing to fix. Its one optional point: `MemberSpec.NameSetting` builds the setting name as `InterfaceName + "Name"`, which holds for every member today, including the Concurrency token, whose default name is `RowVersion`.

## Open follow-ups

- With `SetterAccess.Init`, the backing field `_generated<Member>` can clash with a generated member's name or with a Consumer member of that name. Not in #28; filed as #38.
- A Consumer's own method or property named like a generated accessor (`get_Id`) stays with #32.
