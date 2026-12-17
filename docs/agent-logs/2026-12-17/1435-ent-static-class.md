# DBENT002 for `[Entity]` on a static class

## Goal

Implement #25: `[Entity]` on a static partial class got no Product diagnostic, and the generated file got CS0714 and CS0708.

## Done

- A second descriptor for DBENT002, `EntityMustNotBeStatic`, with its own message. The shared title and description now fit a struct and a static class.
- `EntityTarget` reports it on the name in the first part that has the `static` modifier, which need not be the part with `[Entity]`.
- Help page, README and the `[Entity]` XML docs.

## Decisions

- A static class is treated as a struct is: not an Entity at all, so DBENT002 is the only error on it, also when it is not partial, is file-local or has an invalid setting. A Consumer who removes `[Entity]` has nothing else to fix; one who removes `static` gets any other error then. DBENT003 (C# version) is still reported beside it, as for a struct.
- The Release notes of beta.1 need no change: the version is not published, and they already list DBENT002.
- No new test for an Entity nested in a static class: `A_nested_generic_Entity_inside_generic_and_value_containing_types_generates_and_compiles` already covers it.

## Review

R1 (Standards and Spec) found nothing to fix.

## Open follow-ups

None.
