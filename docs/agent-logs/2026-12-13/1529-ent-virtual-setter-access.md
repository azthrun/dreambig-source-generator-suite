# Virtual and SetterAccess for DreamBig.Entities

## Goal

Implement #19: let a Consumer make every generated member `virtual` and choose the setter style (`Public`, `Protected`, `Private`, `Init`), on one Entity or on the Entity defaults, with Stamping through the interfaces working under every style.

## Done

- `Virtual` and `SetterAccess` on both attributes, and the `SetterAccess` enum.
- A member without a public `set` gets an explicit interface implementation. Under `Init` the member has a private backing field, which that implementation writes.
- DBENT007, with a help page: `Init` in a project below C# 9 or without a usable `IsExternalInit`, reported on the argument, for an Entity or for the Entity defaults. One message names everything that is missing.
- Verify snapshot 2, tests through the existing harness (written test-first), README sections and XML docs.

## Decisions

- A sealed Entity ignores `Virtual` and gets a private setter for `Protected`. Generating what was asked would be a compiler error (CS0549) or warning (CS0628) inside the generated part, and with Entity defaults one sealed Entity is a normal case, not a mistake.
- The generator has its own copy of the enum, since it does not reference the attributes library. The tests set each choice by name, so the copies cannot drift apart.
- A number cast to `SetterAccess` that is none of its choices counts as not set. The spec has no diagnostic for it.
- `IsExternalInit` counts only when the project can use it: many libraries have an internal one, which the compiler does not accept.
- The backing field is named after the canonical member (`_generatedCreatedAt`), not `_createdAt`, which a Consumer may well have.
- Under `Init` the interface writes the field and so does not call an override; C# has no way to call an init accessor later. The README says to combine `Virtual` with `Protected` instead.
- New test-only package `Basic.Reference.Assemblies.NetStandard20`: the .NET 10 references always have `IsExternalInit`, so the diagnostic could not be tested without an older framework's.

## Open follow-ups

- #17, #18 and #20 were worked on in parallel from the same commit, so this branch, `feat/ent-setter-access`, will conflict with theirs in the settings and diagnostics files. #20 also adds diagnostics: whichever merges second renumbers.
