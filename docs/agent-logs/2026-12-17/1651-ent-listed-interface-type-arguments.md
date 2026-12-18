# Listed interfaces with another nullability: the two rare cases

## Goal

Implement #34: no warning in generated code when a generic Entity with Id equality lists `IEquatable<Target<T?>>`, and a README note for a derived Entity that lists the interface of an inherited Member group with another nullability.

## Done

- Id equality writes an explicit `IEquatable<Target<T?>>.Equals` that calls the public `Equals`, only when the listed nullability differs inside the type arguments of the Entity or of a containing type.
- README: CS8766 and CS8644 on a derived Entity, and three ways to avoid them.

## Decisions

- A forwarder instead of disabling CS8614: the public `Equals` keeps its type, and a real mismatch still shows.
- The forwarder names `Target<T?>` again, so the compiler repeated the Consumer's own constraint warning (CS8631, CS8634 or CS8714) in the generated file, as with `where T : class`. Those three are disabled around the forwarder alone; the Consumer still gets the warning where the interface is listed. The triage had not seen this.
- The derived Entity keeps its warning, as decided in triage: it is accurate, on the Consumer's own line, and a forwarder cannot reach a private setter of the base Entity.
- The triage brief named only CS8766 for the derived Entity and had missed CS8644, which the compiler gives when the base Entity implements the interface explicitly: a setter that is not public, or a member with another name than the interface's. Found in review; the README now names both, and its pragma disables both.
- Accepted: an Entity that lists both `IEquatable<X<T>>` and, through its own interface, `IEquatable<X<T?>>`, plain one first, still gets CS8614 in the generated file, as before. The Consumer already gets CS8645 for listing both.
- Accepted: a subclass that lists `IEquatable<X<T>>` again gets CS8644, because the forwarder is an explicit implementation. The warning is accurate.

## Open follow-ups

None.
