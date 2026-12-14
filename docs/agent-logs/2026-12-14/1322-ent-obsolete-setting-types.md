# Obsolete and experimental types in settings

## Goal

Triage and implement #33: the compiler repeated its report of an obsolete `IdType`, `ActorType` or `ConcurrencyTokenType` inside the generated file, where the Consumer cannot suppress it.

## Done

- Every generated file disables CS0612 and CS0618, and the custom IDs (`[Obsolete(DiagnosticId = ...)]`, `[Experimental]`) of the setting types it uses. The Consumer's own argument is still reported.
- Nothing is generated for an Entity whose file would use a type marked `[Obsolete("...", true)]`.
- F1 (review fixes): nothing is generated either when the Entity itself names the error type that its obsolete base Entity also names, since the compiler reports it there. README and XML docs name the two cases where the generated code still has the report. The test for custom IDs that a `#pragma` cannot name asserts the IDs and files; the compiler treats an empty ID as CS0618.
- F2 (review fix): the same holds when the Entity defaults or another base Entity in the project name the error type that the obsolete base Entity also names. The check now looks at every place that names the type, not only the Entity's own setting.
- F3 (review fix): the check compares the type of the group with every type setting in those places. It went through the members still to generate, so it missed an Entity that has them all and would only get the interface (a regression from F2), and it compared only the same setting, so it missed a type named on another one.

## Decisions

- No `#pragma warning disable` without IDs (decided by the maintainer in triage): it would also hide mistakes in the generated code, such as the nullability warnings of #29 and #34.
- "Nothing generated" for an error type (also decided in triage) needs the compiler's error on the setting. It is therefore a fact about the setting (`SettingType.IsReportedAsError`), not only about the type.
- Differs from the brief in one case: when only an obsolete base Entity names the error type, the compiler reports nothing on any setting. A derived Entity that is not obsolete then still gets its code, with CS0619 in it, because leaving the code out would give the Consumer no error at all.
- A custom ID that a `#pragma` cannot name (`LIB-001`, `restore`) is left out, so it stays reported in the generated file.
- Accepted limit: with `[Obsolete] class D : Old`, where `Old` is obsolete as an error and declares `Nested`, an Entity with `IdType = typeof(D.Nested)` gets no generated code, while the compiler reports only a CS0612 warning on `D`. The generator sees the containing type `Old`; the compiler checks the types as written. Telling them apart needs the argument's syntax.
- Accepted limit: an obsolete base Entity names the error type `Old`, and the place where the compiler reports the error names another type built from it, such as `List<Old>`. CS0619 is then still repeated in the derived Entity's file. The build already fails on the setting, and a fix would have to carry the error types inside each setting type through the pipeline.

## Open follow-ups

- A Consumer member marked `[Experimental]` that takes the place of a generated one is reported in the generated forwarder: #36.
