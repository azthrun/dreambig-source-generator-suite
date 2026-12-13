# Virtual and SetterAccess for DreamBig.Entities

## Goal

Implement #19: let a Consumer make every generated member `virtual` and choose the setter style (`Public`, `Protected`, `Private`, `Init`), on one Entity or on the Entity defaults, with Stamping through the interfaces working under every style.

## Done

- `Virtual` and `SetterAccess` on both attributes, and the `SetterAccess` enum.
- A member without a public `set` gets an explicit interface implementation. Under `Init` the member has a private backing field, which that implementation writes.
- DBENT007, with a help page: `Init` in a project below C# 9 or without a usable `IsExternalInit`, reported on the argument, for an Entity or for the Entity defaults. One message names everything that is missing.
- Verify snapshot 2, tests through the existing harness (written test-first), README sections and XML docs.
- F1, fixes from the first review: two libraries that each have a public `IsExternalInit` now give DBENT007 instead of CS8356 in the generated code; the failing cases assert the location and that nothing is generated; `InvalidSetting.Value` is now `Detail`; the help page covers two libraries and types added by another source generator.
- Rebased onto `feat/entities` after Soft delete (#17) and the Concurrency token (#18) landed there; both options apply to their members too, which a test checks for every setter style.

## Decisions

- A sealed Entity ignores `Virtual` and gets a private setter for `Protected`. Generating what was asked would be a compiler error (CS0549) or warning (CS0628) inside the generated part, and with Entity defaults one sealed Entity is a normal case, not a mistake.
- The generator has its own copy of the enum, since it does not reference the attributes library. The tests set each choice by name, so the copies cannot drift apart.
- A number cast to `SetterAccess` that is none of its choices counts as not set. The spec has no diagnostic for it.
- `IsExternalInit` counts only when the compiler would find it: in the project, else in the core library, else in exactly one library that has a usable one. Many libraries have an internal one, which the compiler does not accept, and of two public ones it takes neither. Counting any usable one, as first done, missed that last case.
- One added by another source generator cannot count, since generators do not see each other's output. Declaring it by hand is safe with PolySharp, whose source skips a type the project already has.
- The backing field is named after the canonical member (`_generatedCreatedAt`), not `_createdAt`, which a Consumer may well have.
- Under `Init` the interface writes the field and so does not call an override; C# has no way to call an init accessor later. The README says to combine `Virtual` with `Protected` instead.
- New test-only package `Basic.Reference.Assemblies.NetStandard20`: the .NET 10 references always have `IsExternalInit`, so the diagnostic could not be tested without an older framework's.

## Open follow-ups

- #20 is still on a branch of its own and will conflict with this in the settings and diagnostics files. #20 also took DBENT007; the maintainer decided that #19 keeps it, so #20 renumbers its diagnostics from DBENT008.
- `IsExternalInit` can still be misjudged on an older framework when the only usable one is behind an extern alias or marked `[Embedded]`. Declaring the type in the project should get around it. Not worth more code.
