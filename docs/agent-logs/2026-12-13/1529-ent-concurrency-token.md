# Concurrency token for DreamBig.Entities

## Goal

Implement #18: an opt-in Concurrency token member (`UseConcurrencyToken`, `ConcurrencyTokenType`, `ConcurrencyTokenName`) behind `IHasConcurrencyToken<TToken>`, on one Entity or on the Entity defaults.

## Done

- The three settings on both attributes, the interface, and one more entry in the Member-group table of the generator. The Name template goes through the existing checks, so a wrong one is DBENT006.
- Tests through the existing harness, written test-first; README section, XML docs, and the DBENT006 page.
- F1 (review fixes): rebased onto `feat/entities` once #17 had landed there, and added Verify snapshot 3 (Soft delete with a Concurrency token), since this ticket lands second; the interface's docs also name the Entity defaults as a place that renames the member; the tests share one helper for an Entity's public properties.

## Decisions

- The default member is `byte[]? RowVersion` and the interface `IHasConcurrencyToken<byte[]?>`, although the ticket writes `byte[]`. The spec rules out initialisers, and a `byte[]` without one is CS8618 in the Consumer's build. This is the rule `Id` already has for reference types, now shared by both. Value types stay as written.
- The interface's member is `ConcurrencyToken` and the default name `RowVersion`, so the explicit implementation is there even without a Name template. Only `ConcurrencyTokenName = "ConcurrencyToken"` does without it.
- Setting the type or the name does not switch the group on; only the flag does. This lets the Entity defaults set the type once while Entities opt in one by one.
- No ORM mapping attribute, per ADR 0009; the README says to configure the token in the ORM.
- Developed on `feat/entities-concurrency-token`, off `feat/entities`, because #17 and #19 were in progress in other sessions at the same time.
- Soft delete comes before the Concurrency token everywhere (settings, generated members, docs), the order the spec lists them in.

## Open follow-ups

- `DeclaredSettings` and `EntitySettings` are positional records with runs of parameters of the same type, so a swapped pair compiles; each Member group makes them longer. A small record per Member group would remove that.
- `ConcurrencyTokenType` has the same gap as `IdType` and `ActorType` in #27: a type that no property can have fails inside the generated code.
