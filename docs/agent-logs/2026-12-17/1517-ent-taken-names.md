# Diagnostics for names that Id equality and accessors need

## Goal

Triage and implement #32: a name that Id equality or an accessor of a generated member needs could already be taken by something of the Entity, so the compiler errors appeared in the generated file.

## Done

- DBENT014 also when the Entity's type parameter, its own name, or a non-method member it declares has the name of a generated equality method or operator. Its advice is now "remove or rename your own", which fits those too.
- DBENT016 also for a Name template that gives `op_Equality` or `op_Inequality` while Id equality is generated, and for a generated member whose accessor name (`get_Id`, `set_Id`) is taken.
- An `op_Equality` or `op_Inequality` method gives DBENT014 only with the signature of the generated operator: not generic, and two parameters of the Entity's type without `in`, `ref` or `out`.
- Help pages, README and XML docs.

## Decisions

- CS0695 (`Target<T> : IEquatable<Target<int>>`, `Target<T> : IHasId<T>`) is left to the compiler: the error is on the Consumer's own declaration and names both interfaces, a setting avoids it, and detecting it needs a type unification check of our own.
- What counts as a clash follows probes of the compiler: for a method it ignores type parameters, `static` and the return type, but not the parameter's type or `in`/`ref`. Inherited members never clash.
- `EntityTarget.AccessorNamedMembers` holds only members named `get_` or `set_` something, so other edits leave the model unchanged.

## F1: fixes from review R1

- Setter clashes compare `TypeNames.ComparisonKey` instead of the written type: to C#, `dynamic` and `object`, or tuples with other element names, are one type in a signature. The `ComparisonKey` of `ActorType` could not be used as it is, because it merges `int` and `int?`, which are different signatures.
- Each generated member carries that key as data (`MemberSpec.TypeKey`). Working it out afterwards from the written type with a `?` appended would break silently when the way types are written changes.
- DBENT014 has a title and Cause that also fit a type parameter or the Entity's own name. The rule is unshipped, so its title can still change.
- `EqualityObstacles` and `FindObstacles` replace `OwnEquality` and `FindOwn`, since what they hold is no longer only an equality.

## F2: fixes from review R2

- A generic `op_Equality` or `op_Inequality` method, or one with an `in`, `ref` or `out` parameter, is an overload the compiler accepts beside the generated operators, so it no longer gives DBENT014.
- A real `operator ==` or `!=` with `in` parameters still does: its signature differs too, but it is an equality of the Entity's own.

## F3: fixes from review R3

- An inherited plain method with the signature of a generated operator no longer gives DBENT014: the compiler lets an operator hide it without a warning. A `virtual`, `abstract` or overriding one still does, because hiding it gives CS0114 or CS0533 in the generated file. So "Inherited members never clash" under Decisions does not hold for those, nor for inherited abstract properties and events (F4).
- The DBENT014 page says that such plain methods count, and when an inherited one does.

## F4: fixes from review R4

- An inherited abstract property or event named like an operator gives DBENT014: an operator cannot hide it (CS0533). Any other inherited non-method member still does not, a virtual one or an abstract nested type included.
- For the operators, only the nearest base class with an accessible member that the operator would hide decides, as in the compiler. So a virtual method that a nearer class already hides no longer gives DBENT014, but one behind a `private new` member does. Each case was probed with hand-written operators.
- This is a separate walk over the base classes (`FindOperatorObstacle`), so that the rules for `Equals` and `GetHashCode` stay as they were.
- When the Entity itself has such a member, what it inherits under the same operator name is no longer listed in the message; its own decides.

## Review

R5 found nothing to fix. It compared DBENT014 with the compiler's verdict on hand-written operators over about 100,000 combinations of own and inherited members, with no mismatch.

## Open follow-ups

Still compiler errors in the generated file, not in #32; filed as #39:

- The Entity's own `operator ==` with a Name template `op_Equality` (a record gets the same errors, since it has operators of its own), and `[IndexerName("Id")]` on its own indexer (both CS0102).
