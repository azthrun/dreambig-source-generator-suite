# DreamBig.Entities uses one `[Entity]` attribute with flags, not one attribute per Member group

A **Consumer** opts in with a single `[Entity]` on a `partial` class or record, and every setting has a default in `[assembly: EntityDefaults]`. Identity, Timestamps, and Actor are on by default with opt-out flags; Soft delete, Concurrency token, and Id equality are off by default with opt-in flags. The goal of the **Product** is to remove repetition, and a typical **Entity** needs no arguments at all. Composability still exists where it matters, in the per-**Member group** interfaces used for **Stamping** (ADR 0009). Once released, the attribute's property names are public API, so reshaping it is a breaking change.

## Considered Options

- **One attribute per Member group** (`[HasId] [Timestamped] [ActorStamped] …`): rejected. It means three to five attributes on every Entity, which moves the boilerplate instead of removing it.
- **Both a bundle and per-group attributes**: rejected. It gives two ways to say one thing and twice the diagnostics surface.
- **A generic `[Entity<TId>]` for the Id type**: rejected in favour of `IdType = typeof(...)`. Generic attributes need C# 11, which shuts out .NET Framework projects, where NHibernate users are common.
