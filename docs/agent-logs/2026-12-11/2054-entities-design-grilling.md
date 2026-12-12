# Design the first Product: DreamBig.Entities

## Goal

Sharpen the maintainer's idea for the suite's first Product before planning. The idea is a source generator that adds the common entity members (Id, audit timestamps, and so on) so Consumers stop hand-writing them on every entity. Run as `/grill-with-docs`: an interview in rounds, recording terms and hard-to-reverse decisions as they settled.

## Done

- Ran seven interview rounds to an empty frontier and confirmed a shared understanding with the maintainer.
- `GLOSSARY.md`: new DreamBig.Entities section with **Entity**, **Member group**, **Entity defaults**, **Name template**, **Stamping**.
- ADR 0009 (declare-only, ORM-agnostic) and ADR 0010 (one `[Entity]` attribute with flags).
- Published the spec as #12 (`ready-for-agent`). Its single test seam is the scaffold's generator harness: compile-and-run, diagnostics, caching, and at most five Verify snapshots.
- Split #12 into 11 tickets, #13–#23. Each is a sub-issue of #12 with native blocking edges and the `ready-for-agent` label. #13 (scaffold plus a default Entity) is the only one that can start now.

## Decisions

The agreed design, which is the input for `/to-spec`:

- Name `DreamBig.Entities`, short code `ENT`.
- Opt-in:
  - `[Entity]` on a `partial class` or `partial record class`. Nested and generic types are fine.
  - A struct, or a type missing `partial`, gets an error.
  - `[assembly: EntityDefaults]` takes every setting, and per-Entity values override it.
- Member groups and defaults:
  - Identity: on, `Id: Guid`, `IHasId<TId>`.
  - Timestamps: on, `CreatedAt: DateTimeOffset` and `UpdatedAt: DateTimeOffset?`, `ITimestamped<TTimestamp>`.
  - Actor: on, `CreatedBy`/`UpdatedBy: string?`, `IActorStamped<TActor>`.
  - Soft delete: off.
    - `IsDeleted` and `DeletedAt`, whatever `UseTimestamps` is set to, via `ISoftDeletable<TTimestamp>`.
    - `DeletedBy` only when Actor is on, via `IDeletionActorStamped<TActor>`.
  - Concurrency token: off, `RowVersion: byte[]`, `IHasConcurrencyToken<TToken>`.
  - Tenant is out of scope.
- Flags:
  - `UseId`, `UseTimestamps`, `UseActor` (opt-out).
  - `UseSoftDelete`, `UseConcurrencyToken`, `UseIdEquality` (opt-in).
  - `Virtual` (off by default).
- Types:
  - `IdType`, `ActorType` and `ConcurrencyTokenType` accept any type, set via `typeof`.
  - `TimestampType` accepts only `DateTimeOffset` or `DateTime`.
- Name templates:
  - One per member. The only placeholder is `{Entity}`.
  - An invalid template or a result that isn't a valid identifier gets an error.
  - A renamed member satisfies its interface by explicit forwarding.
- `SetterAccess` enum: `Public` (default), `Protected`, `Private`, `Init`.
  - It applies to the whole Entity, with no per-group override.
  - The interfaces keep `{ get; set; }`, so Stamping works under every choice (`Init` uses a backing field).
  - `Init` without C# 9 or `IsExternalInit` gets an error.
- Id equality (`UseIdEquality`):
  - Generates `IEquatable<T>`, `Equals`, `GetHashCode` and `==`/`!=`.
  - Unsaved entities (Id still `default`) are equal only by reference.
  - The type check is `is <root Entity>`, so ORM proxies compare equal.
  - Only the root `[Entity]` of a hierarchy emits it.
  - Errors: on a record, or without Identity.
  - Warning: when the Consumer already defines equality, and generation is skipped.
  - The hash-change-on-save caveat is documented in the XML docs.
- Collisions:
  - A member inherited from an `[Entity]` base is skipped silently.
  - Any other same-type collision is skipped with a warning listing the members.
  - A type mismatch is an error, and that group's interface is not emitted.
- Hierarchies:
  - A derived Entity generates only the groups its base lacks.
  - A conflicting type or name for a group the base already has: error.
  - Opting out of a group the base has: warning that the setting has no effect.
- Left out on purpose: no initialisers, no helper methods (`MarkDeleted`, `Touch`), no ORM mapping attributes.
- Generated members carry full XML docs for IntelliSense.
- Consumers need C# 8 or later, documented in the README with an error diagnostic below it.
- The README shows EF Core and NHibernate mapping snippets.
- Abandoned:
  - Composable per-group attributes: the maintainer first picked them, then dropped them when they contradicted the single attribute with defaults and flags. See ADR 0010.
  - A generic `[Entity<TId>]`: it would shut out C# < 11.
  - Non-generic `object`-typed interfaces: they box values and aren't type-safe.

## Open follow-ups

- Implement #13 first (scaffold with `tools/new-product.cs --name DreamBig.Entities --code ENT`), then work the frontier. Tickets that run in parallel (#14/#16, then #17/#18/#19) all edit the shared `[Entity]` settings, so expect small merge conflicts.
