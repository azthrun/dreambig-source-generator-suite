# An error for setting types that the generated members cannot have

## Goal

Implement #27: `IdType`, `ActorType` and `ConcurrencyTokenType` accepted any type, so the compiler errors appeared in the generated file.

## Done

- DBENT015, with two kinds of problem. A type that is wrong for every Entity (`UnusableType`) goes through `DeclaredSettings.FindInvalid`, as DBENT005 does. A type that only this Entity cannot have, less accessible or file-local, is found in `EntityPart`.
- Accessibility is carried as data (`TypeAccess.cs`): `AccessLimit` on a setting's type, `AccessScope` on the Entity and the types containing it.
- `EntityTarget.LocationOf` gives a setting's argument, else the Entity's name; #28 needs the same.

## Decisions

- The accessibility rules follow the compiler, also for nested `protected` and `private` types. A simpler check (public or not) would turn valid code into an error. A test compares the generator with the compiler's CS0053 for every mix of accessibilities. It showed that one enclosing type has to satisfy both halves of `private protected`.
- A `ref struct` as a type argument is allowed where the type parameter allows it, such as `Action<Span<int>>`, which compiles today.
- A third message covers a type that a base Entity decides (`ActorType` for `DeletedBy`). Advising the Entity to set its own would lead to DBENT010.
- Static classes and `ref struct`s inside another type (`List<Tools>`, `Span<int>[]`) are already a compiler error on the argument. They give DBENT015 too, because the generated file would otherwise repeat the compiler's error.
- Accepted limit: an Entity that already has all the members of a `file` type gets no DBENT015, as the issue asks. Its generated interface still names the type, so the compiler repeats an error there. The Consumer's own member is already an error (CS9051).

## Open follow-ups

- An interface with static abstract members, such as `INumber<int>`, still fails in the generated file (CS8920): #37, since #27 does not list it.
