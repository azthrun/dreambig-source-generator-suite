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

## Open follow-ups

- A derived Entity that sets, for example, `IdType` to an emitted type while its base Entity already has the Identity group gets no report. A type the generator sees gives DBENT010 there. The brief covers only settings that decide a generated member.
