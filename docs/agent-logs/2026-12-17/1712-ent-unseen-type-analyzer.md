# Types from another source generator

## Goal

Implement #35: tell the Consumer when an Entity's own member or type setting names a type that another source generator emits. The generator cannot see such a type and left the report to the compiler, which finds it and reports nothing.

## Done

- `UnseenTypeAnalyzer`, the suite's first analyzer, in the generator's assembly (ADR 0012). It reports DBENT009 for a member and the new DBENT017 for a setting, only when the type exists in the final compilation.
- The tests run a second real generator beside the Product's. One test packs the Product and runs what the package contains.
- DBENT009 and DBENT017 pages, README, Release notes of the unreleased `1.0.0-beta.1`.

## Decisions

- **Deviation from the brief.** It said that the generated code does not change and also that a mismatch with a type from post-initialization output is reported once, by the generator. Both cannot hold: in the final compilation that case looks the same as the silent one. The generator now writes a comment above the Entity's generated part, only when it left a type to the compiler; any other output is the same as before.
- The comment names the member or setting and the type used instead, no path or position, so the output stays deterministic and an edit elsewhere does not change it. The analyzer finds the place itself.
- When the setting that decides a member's type is missing too, only the setting is reported, also if the two types differ. DBENT009 would compare the member with a fallback type.
- A setting that a base Entity decides is reported on the base Entity only.
- A type for `TimestampType` gets another hint in DBENT017: declaring it would only lead to DBENT005.
- **Global usings.** Another generator can also emit a `global using`, which gives the same silent result, so it is reported under the same IDs and in the same places. The messages had assumed an emitted type and contradicted themselves, such as "type 'System.Guid', but ... type 'System.Guid'".
  - DBENT009 has a message of its own when the member's final type is that of the generated member, by the same comparison the generator uses. When the types differ, the old message is right however the type was found.
  - DBENT017 names only a global using when the whole type is from referenced assemblies, since the generator sees those. A type in the project can be emitted or written by hand behind an emitted alias, and the final compilation does not tell, so that text covers both. It says "ignores the setting" when the setting asks for the type that is used anyway.
  - The advice says to write an alias under another name, because repeating an emitted alias is CS1537. Repeating a namespace using is fine.
- **Interface the Entity already has.** An Entity that names the interface through the emitted using too, such as `IHasId<Key>`, can implement it without the generator. DBENT009 is then wrong, so the comment for a member also holds the Member group's interface, and the analyzer reports nothing when the Entity implements it.
  - It compares interfaces, not the member's type: `UpdatedAt`, `DeletedAt` and `IsDeleted` do not have the interface's type argument.
  - Listing the interface is not enough. An Entity that lists but does not implement it keeps DBENT009 beside the compiler's error, which does not say why.
  - Implementing it somehow is not enough either: the interface could silently use other data, such as the `Id` of a base class that the Entity's own hides, or an `Id` beside the one that `IdName` names. So each interface member must be implemented explicitly on the Entity itself, or by the member that the group's name for it means inside the Entity. The comment therefore also lists the interface members that have another name on the Entity.
  - A needless DBENT009 in a very rare shape is accepted over silence: an explicit implementation in a base class that does reach the right member, or an override of a base class's implementation.
  - With `UseIdEquality`, the Entity still silently loses the equality, so the comment then leaves the interface out and DBENT009 stays.
- The comment holds the type as the generated code writes it for a setting too, so DBENT017 now shows `string?` where it showed `string`.

## Open follow-ups

- A derived Entity that sets, for example, `IdType` to an emitted type while its base Entity already has the Identity group gets no report. A type the generator sees gives DBENT010 there. The brief covers only settings that decide a generated member. This is #40.
