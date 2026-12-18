# Experimental Consumer members

## Goal

Implement #36: the forwarder that reaches a Consumer member marked `[Experimental]` repeated the compiler's error (EXP001) inside the generated file, where the Consumer cannot suppress it.

## Done

- Each Consumer member that a generated forwarder reaches adds its experimental IDs to the generated file's `#pragma warning disable`, next to CS0612, CS0618 and the setting types' custom IDs.
- The IDs come from what the compiler reports in the forwarder (see Decisions for the semantics); a first version that collected every `[Experimental]` on the member, its accessors, every overridden property and their assemblies disabled IDs the compiler never reports there, and review round 1 caught it.
- Review fixes: theory tests assert the exact `#pragma` line for override chains, `[Obsolete]` with `[Experimental]`, experimental Entities and assemblies, and members from a referenced assembly; the referenced-assembly test runs on C# 8 and latest and calls the forwarder; `MemberGroup.ForwardedExperimentalIds` and `MemberGroup.HasForwarder` hold the forwarder rule that the renderer and `EntitySource.CustomIds` share.
- Review round 2 refactor, no behaviour change: `ObsoleteAttributes` walks a type and its containing types in one place (`SelfAndContainingTypes`) and lists "module, then assembly" once (`ModuleThenAssemblyOf`); `AttributesOnAssemblyOf` is renamed `ExperimentalAttributesOnModuleOrAssemblyOf`, since it returns only `[Experimental]` and takes members too; the test helper `PragmaLine` finds the `#pragma warning disable` line instead of reading line 3.
- README, "Members you already have": an obsolete or experimental member gives no report in the generated code, except an ID that a `#pragma` cannot name.

## Decisions

- `#pragma` over `[Experimental]` on the forwarder (decided by the maintainer in triage), consistent with #33's named-IDs-only rule.
- IDs that a `#pragma` cannot name stay reported (decided in triage). For a member that leaves only preprocessor keywords such as `restore`: the compiler rejects an `[Experimental]` ID that is not an identifier (CS9211), so `LIB-001` cannot occur on a member, and the brief's `LIB-001` test case was dropped.
- What the compiler reports, established with throwaway tests that stripped the custom IDs from the generated `#pragma` and listed the diagnostics left in the generated file (Roslyn 5.0; matches `ObsoleteAttributeHelpers.GetObsoleteDiagnosticKind`):
  - For an overriding property only the property it overrides first, and that property's `get` and `set`, count; an attribute on an override or its accessors is ignored.
  - Each of those symbols gives at most one ID: none if it has `[Obsolete]` (also with `[Experimental]`), else its own `[Experimental]`, else its module's, else its assembly's. So an assembly-wide ID still applies to accessors without their own attribute.
  - Nothing experimental is reported where the use is in experimental code: the Entity, a containing type (unless that type is also `[Obsolete]`), or the Consumer's own module or assembly has `[Experimental]`. An `[Obsolete]` forwarder or Entity does not suppress it.
- An `[Obsolete(DiagnosticId = ...)]` member needs nothing new: the forwarder is already marked `[Obsolete]`, and obsolete code may use obsolete members.

## Open follow-ups

- `ObsoleteAttributes.FindCustomIds` (setting types, #33) probably disables more than the compiler reports in the same ways (module and assembly IDs both, an experimental Entity, `[Obsolete]` with `[Experimental]` on one type). Not verified; out of scope here, worth its own issue.
