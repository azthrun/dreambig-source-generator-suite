# Interfaces an Entity lists itself with another nullability

## Goal

Implement #29, which also covers #31: an Entity that lists a generated interface itself, such as `IActorStamped<string>`, compiles without warnings.

## Done

- The generated part follows the nullability with which the Entity already has an interface: listed directly, through an interface of the Consumer's own, or only named by an explicit implementation. Where the interface's type then differs from the member's, an explicit implementation forwards with `!`.
- The same for `IEquatable` with Id equality, and for nullability inside a type argument (`IActorStamped<List<string?>>`).
- Id equality compares with `default!` when the listed nullability differs from the generated one. On netstandard2.0, `EqualityComparer<string>.Default.Equals(id, default)` gave CS8625: its `Equals` has no nullable annotations there.
- README: what such an interface exposes, and that it can return `null`.

## Decisions

- Interfaces are matched by their name without nullable annotations. The key of a setting's type keeps the `?` of a value type, since `IActorStamped<int>` and `IActorStamped<int?>` are different interfaces. The existing `ComparisonKey` does not tell those two apart.
- The Entity's explicit implementations are matched by the same key. That replaces the list of each one with and without `?`, which missed nullability inside the type argument.
- An interface listed in code without nullable annotations does not count: it fits any nullability, so the generated output stays as it was.
- Interfaces of a base class do not count: the Entity can list them again with another nullability without a warning.

## Open follow-ups

- A derived Entity that lists an interface of a Member group its base Entity has, with another nullability, still gets CS8766. Nothing is generated for that group on the derived Entity, and a forwarder there could not reach a private setter of the base.
- `class Target<T> : IEquatable<Target<T?>>` still gets CS8614 with Id equality: the nullability differs inside the Entity's own type arguments.
