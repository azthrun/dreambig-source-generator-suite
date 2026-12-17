# Diagnostics for names that Id equality and accessors need

## Goal

Triage and implement #32: a name that Id equality or an accessor of a generated member needs could already be taken by something of the Entity, so the compiler errors appeared in the generated file.

## Done

- DBENT014 also when the Entity's type parameter, its own name, or a non-method member it declares has the name of a generated equality method or operator. Its advice is now "remove or rename your own", which fits those too.
- DBENT016 also for a Name template that gives `op_Equality` or `op_Inequality` while Id equality is generated, and for a generated member whose accessor name (`get_Id`, `set_Id`) is taken.
- An `op_Equality` or `op_Inequality` method without exactly two parameters no longer gives DBENT014.
- Help pages, README and XML docs.

## Decisions

- CS0695 (`Target<T> : IEquatable<Target<int>>`, `Target<T> : IHasId<T>`) is left to the compiler: the error is on the Consumer's own declaration and names both interfaces, a setting avoids it, and detecting it needs a type unification check of our own.
- What counts as a clash follows probes of the compiler: for a method it ignores type parameters, `static` and the return type, but not the parameter's type or `in`/`ref`. Inherited members never clash.
- `EntityTarget.AccessorNames` holds only members named `get_` or `set_` something, so other edits leave the model unchanged.

## Open follow-ups

Still compiler errors in the generated file, not in #32:

- A method `set_Id(dynamic)` beside an `object` Id, or one whose tuple parameter has element names: same type to the compiler, but not to the string comparison.
- The Entity's own `operator ==` with a Name template `op_Equality`, and `[IndexerName("Id")]` on its own indexer (both CS0102).
