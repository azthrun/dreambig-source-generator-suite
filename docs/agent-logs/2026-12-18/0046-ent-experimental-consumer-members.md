# Experimental Consumer members

## Goal

Implement #36: the forwarder that reaches a Consumer member marked `[Experimental]` repeated the compiler's error (EXP001) inside the generated file, where the Consumer cannot suppress it.

## Done

- Each Consumer member that a generated forwarder reaches adds its experimental IDs to the generated file's `#pragma warning disable`, next to CS0612, CS0618 and the setting types' custom IDs.
- The IDs come from the member, its accessors, every property it overrides and their accessors, and the module or assembly of each, matching what the compiler checks.
- README, "Members you already have": an obsolete or experimental member gives no report in the generated code, except an ID that a `#pragma` cannot name.

## Decisions

- `#pragma` over `[Experimental]` on the forwarder (decided by the maintainer in triage), consistent with #33's named-IDs-only rule.
- IDs that a `#pragma` cannot name stay reported (decided in triage). For a member that leaves only preprocessor keywords such as `restore`: the compiler rejects an `[Experimental]` ID that is not an identifier (CS9211), so `LIB-001` cannot occur on a member, and the brief's `LIB-001` test case was dropped.
- An `[Obsolete(DiagnosticId = ...)]` member needs nothing new: the forwarder is already marked `[Obsolete]`, and obsolete code may use obsolete members.

## Open follow-ups

None.
