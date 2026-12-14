# Obsolete and experimental types in settings

## Goal

Triage and implement #33: the compiler repeated its report of an obsolete `IdType`, `ActorType` or `ConcurrencyTokenType` inside the generated file, where the Consumer cannot suppress it.

## Done

- Every generated file disables CS0612 and CS0618, and the custom IDs (`[Obsolete(DiagnosticId = ...)]`, `[Experimental]`) of the setting types it uses. The Consumer's own argument is still reported.
- Nothing is generated for an Entity whose file would use a type marked `[Obsolete("...", true)]`.

## Decisions

- No `#pragma warning disable` without IDs (decided by the maintainer in triage): it would also hide mistakes in the generated code, such as the nullability warnings of #29 and #34.
- "Nothing generated" for an error type (also decided in triage) needs the compiler's error on the setting. It is therefore a fact about the setting (`SettingType.IsReportedAsError`), not only about the type.
- Differs from the brief in one case: when an obsolete base Entity names the error type, the compiler reports nothing there. A derived Entity that is not obsolete then still gets its code, with CS0619 in it, because leaving the code out would give the Consumer no error at all.
- A custom ID that a `#pragma` cannot name (`LIB-001`, `restore`) is left out, so it stays reported in the generated file.

## Open follow-ups

- A Consumer member marked `[Experimental]` that takes the place of a generated one is reported in the generated forwarder: #36.
