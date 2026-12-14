# Id equality for DreamBig.Entities

## Goal

Implement #22: an opt-in `UseIdEquality` that gives the root Entity of a hierarchy `IEquatable<T>`, `Equals`, `GetHashCode`, `==` and `!=` based on its Id.

## Done

- The setting on both attributes; `IdEquality` decides whether an Entity gets the equality, and `EntitySource` writes it.
- DBENT012 (error, on a record), DBENT013 (error, without Identity) and DBENT014 (warning, the Entity has its own equality), each with a help page. DBENT011 has a second message for Id equality.
- Tests through the existing harness, written first; snapshot 4; README section; `GLOSSARY.md` defines Id equality.
- F1 (review fixes): the generated docs of `==` and `!=` mention unsaved Entities; the DBENT014 page and the `FindOwn` doc say exactly which inherited members count; the README and `UseIdEquality` docs say how Ids are compared.
- F2 (review fixes): tests for what `FindOwn` counts and does not count, each checked by a mutation that the suite missed before, and for an edit in another file; the DBENT013 page covers `UseId = false` from the Entity defaults; a local function no longer shares the name of the type `IdEquality`.
- F3 (review fix): six more test rows for what `FindOwn` counts (a newly declared abstract `Equals(T)` in a base class, `Equals(dynamic)`) and does not count (an explicit `IEquatable<string>`, generic `Equals` and `GetHashCode`, `Equals(in T)`), each checked by a mutation. `Equals<T>(T value)` has no row: it wins the probe's `Equals(object)` calls, so the probe cannot compare through it.

## Decisions

- The Id is read through `IHasId<T>`, not through the member. The interface is the one path that always reaches the Id that Stamping sets: also when the Entity implements it explicitly itself, and without a warning when the Consumer's own `Id` is obsolete.
- `Equals(T)` is `virtual` when `Virtual` is on. NHibernate's proxy validation refuses a type with a public method that is not virtual.
- An unsaved Entity's hash code is `RuntimeHelpers.GetHashCode`, not `base.GetHashCode()`, which may be abstract or not by reference.
- `UseIdEquality` from the Entity defaults is also an error on a record or without Identity, so nothing silently lacks the equality the assembly asked for. The way out is `UseIdEquality = false` on that Entity. Loosening this later breaks no Consumer; tightening it would.
- After DBENT012 to DBENT014 the Member groups are still generated, as after DBENT010.
- The ticket does not say what happens when a derived Entity sets `UseIdEquality` differently from its root. Staying silent would hide that it does nothing, so it is DBENT011, whose meaning (unshipped) is now "a setting on a derived Entity has no effect". A derived record gets DBENT012 instead, since the DBENT011 advice would only move the error to the root.
- "Already defines equality" goes by what the generated members would collide with or replace: overloads with other parameters do not count; `==` and `!=`, an explicit `IEquatable<T>.Equals`, and concrete overrides inherited from a base class do. An abstract override in a base class does not: the generated one implements it.
- All or nothing: a Consumer who wrote only `GetHashCode` gets no generated `Equals`, since the two might disagree.
- "The same Id" is the Id type's own equality, so an array as `IdType` compares by reference. This is documented, not changed, and gets no diagnostic.

## Open follow-ups

- None.
