# Soft delete for DreamBig.Entities

## Goal

Implement #17: an opt-in Soft delete Member group (`UseSoftDelete`) with `IsDeleted`, `DeletedAt` and, when Actor is on, `DeletedBy`, each renamable, on one Entity or on the Entity defaults.

## Done

- `UseSoftDelete`, `IsDeletedName`, `DeletedAtName` and `DeletedByName` on both attributes; `ISoftDeletable<TTimestamp>` and `IDeletionActorStamped<TActor>` in the attributes library.
- The effective settings carry the Soft delete types separately from those of Timestamps, so Soft delete does not depend on `UseTimestamps`.
- Invalid templates for the new names are DBENT006, through the existing check; DBENT005 and DBENT006 pages updated.
- Tests through the existing harness, written test-first; README section and XML docs.
- F1 (review fixes): the `UseActor` docs (both attributes and the README) now say that it also governs `DeletedBy` and `IDeletionActorStamped<TActor>` on an Entity with Soft delete; the follow-up on the two interfaces now names ADR 0009.

## Decisions

- In the generator, Soft delete is two entries of the Member-group table, because `DeletedBy` has an interface of its own that depends on Actor. To a Consumer it is one Member group with one switch.
- Soft-delete members come after the Actor members, so the generated code of an Entity without Soft delete does not change (snapshot untouched).
- No diagnostic when `DeletedByName` is set but Actor is off: the name has no effect, as with the other templates of a group that is off.
- No new snapshot: Verify snapshot 3 (Soft delete with a Concurrency token) goes to whichever of #17 and #18 lands second, and #18 is still open.

## Open follow-ups

- #18 adds Verify snapshot 3.
- `GLOSSARY.md` says a Member group is exposed through one interface, and ADR 0009 says "one generic interface per Member group"; Soft delete has two, as the spec (#12) asks, which contradicts both. The wording of both needs a decision by the maintainer.
- The new names can clash with other members like the existing ones can (#28).
