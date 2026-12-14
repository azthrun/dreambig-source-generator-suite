# Stamping guide and first Release notes for DreamBig.Entities

## Goal

Implement #23: a README that explains Stamping and the EF Core and NHibernate mapping, with examples that are known to compile, and the Release notes of the first version.

## Done

- README: sections Stamping (an ORM-neutral `EntityStamper` on `TimeProvider`), EF Core and NHibernate (mapping plus the hook that calls the stamper); the C# 8 floor and the `Init` requirements together under Install.
- `ReadmeTests` compiles every C# example of the README through the existing harness, checks that the generated code shown is what the generator writes, and runs the stamper and both hooks.
- Release notes `v1.0.0-beta.1.md`; the release gate passes for that tag.
- No new snapshot: the Product stays at five.
- F1 (review fixes): the NHibernate version number gets its type (NHibernate took it for an `int`), the listener is appended instead of replacing existing ones, and the EF Core interceptor keeps the owned values of a soft-deleted Entity, which were wiped. The README now states the interceptor's limits, `--prerelease`, and that `Where` is raw SQL; the notes link to the tag instead of `main`. The tests cover these, and compare the whole generated `Order` with the README. The interceptor and the `long` version were also run once against SQLite in a throwaway project.

## Decisions

- The first version is `1.0.0-beta.1`, my choice, since the ticket names no version. Its features are complete, which is what `docs/releasing.md` calls a beta, and the doc commits `v1.0.0.md` only after a clean `rc`.
- The tests read the README itself instead of copies of its examples, so the two cannot drift apart. The examples of one `##` section are compiled together; EF Core and NHibernate also get those of Stamping.
- The README includes an NHibernate listener, which the ticket does not ask for. NHibernate writes a copy of the values that it took before calling the listener, so calling the stamper alone would silently store nothing. The listener copies only what the stamper changed: copying everything would overwrite the next Concurrency token with the old one.
- The committed NHibernate test opens no database: it builds the session factory and calls the listener directly. The README's code was also run once against SQLite in a throwaway project, where insert, update through a proxy, and conflict detection worked.
- The `MarkDeleted` example under Soft delete is gone, since `EntityStamper.Deleted` does the same.
- EF Core and NHibernate are dependencies of the tests project only (ADR 0009).

## Open follow-ups

- None.
