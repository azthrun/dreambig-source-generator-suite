# Scaffold DreamBig.Entities with a default Entity

## Goal

Implement #13, the first ticket of the DreamBig.Entities spec (#12): scaffold the Product with the repo tool and replace the scaffold's example attribute and generator with `[Entity]`, which gives a `partial` class or record class the default Identity, Timestamps and Actor Member groups and their interfaces.

## Done

- Scaffolded the Product with `dotnet run tools/new-product.cs -- --name DreamBig.Entities --code ENT`, without `--sample`, and committed the untouched scaffold first.
- Attributes library: `EntityAttribute` (classes only, no settings yet), `IHasId<TId>`, `ITimestamped<TTimestamp>` (`where TTimestamp : struct`, `UpdatedAt` is `TTimestamp?`), `IActorStamped<TActor>`, all with Consumer-facing XML docs.
- Generator: `ForAttributeWithMetadataName` on `EntityAttribute`, one tracked step (`Entities`) producing a value-equatable `EntityTarget` (strings, an `EquatableArray<T>`, and problems kept as diagnostic ID + `LocationInfo` + arguments). It emits `Id: Guid`, `CreatedAt: DateTimeOffset`, `UpdatedAt: DateTimeOffset?`, `CreatedBy`/`UpdatedBy: string?` as public auto-properties with no initialisers, each with XML docs that point at its interface member, plus the three interfaces on the type. Nested Entities re-declare their containing types (class, struct, ref struct, record, record struct, interface) with type parameters as declared.
- Diagnostics, each with a help page: DBENT001 (the Entity or a containing type is not `partial`; on that type's name), DBENT002 (struct or record struct; on its name), DBENT003 (LangVersion below C# 8; on the Entity's name).
- Tests, all through the scaffold's harness: compile-and-run (stamp through each interface, read back through interface and member, defaults before stamping) for a class, a record class and on C# 8; keyword namespace; nested generic Entity in generic and record-struct containing types; the three diagnostics by ID, path, span, line/column and help page; caching for a class, a nested generic Entity and a diagnostic case; Verify snapshot 1 (default Entity).
- The harness now parses Consumer code with `DocumentationMode.Diagnose` and gives the driver the Consumer's parse options, so a generated public member without XML docs fails every compile-and-run test with CS1591 (checked by removing the docs temporarily).
- README: what the Product generates and why, install, the C# 8 floor, a usage example with its generated result, a Stamping example through the interfaces, and the diagnostics table.
- F1 (review fixes): an Entity nested in a `ref struct` re-declared it as `partial ref struct` (CS1585, since `ref` must precede `partial`), so the model now holds each re-declared type as a `TypeDeclaration` (modifier, keyword, name) rendered as `ref partial struct`; a compile-and-run theory covers containing `ref`, `readonly ref`, `readonly` struct and `readonly` record struct (`readonly` need not be repeated on the generated part). DBENT001 on a top-level Entity named it twice, so it now has its own message ("The Entity 'X' must be declared partial so DreamBig.Entities can add its members"), the containing-type message is unchanged, and the help page shows both. Smaller cleanups: one descriptor array (`Diagnostics.All`) instead of an ID switch, the five default members rendered from a private `MemberSpec` table (output byte-identical, snapshot unchanged), `Declare` renamed `DeclarationOf`.

## Decisions

- No `--sample`: the flag only adds a `samples/DreamBig.Entities.Sample` console project. The reference generator, diagnostic and tests come with every scaffold, and the tests project's harness is the spec's one test seam, so a sample would be an extra project to maintain with nothing to show yet.
- `IActorStamped<TActor>` declares `TActor CreatedBy`, not `TActor? CreatedBy`, and the Entity implements `IActorStamped<string?>`. An unconstrained `TActor?` means "maybe default", which for a value type is the type itself, so a later `ActorType = typeof(Guid)` with `Guid?` members could not implement it. `ITimestamped` instead constrains `TTimestamp : struct`, since the spec allows only `DateTimeOffset` and `DateTime`, so `UpdatedAt` is a real `Nullable<T>`.
- DBENT001 also covers a non-`partial` containing type of a nested Entity, located on that type's name: the generated part has to re-declare it, so it fails for the same reason. One rule, since the fix is the same.
- DBENT002 is reported even though `AttributeUsage(Class)` already makes the compiler report CS0592 on the attribute: the spec asks for a clear Product error, and `ForAttributeWithMetadataName` still finds the attribute on a struct. The predicate therefore also accepts struct and record struct declarations.
- DBENT003 reads the language version from the Entity's own syntax tree options in the transform, not from `ParseOptionsProvider`: it is the same project-wide value, needs no extra combined input, and lands in the model as data. It is reported per Entity on its name, so it is navigable, rather than once with no location.
- Problems are stored as an index into `Diagnostics.All` rather than holding a `DiagnosticDescriptor`, so the model holds only the value types CODING_STANDARDS lists. Not by diagnostic ID (the first version), since DBENT001 now has two descriptors with the same ID: one message for the Entity itself, one naming both a containing type and the Entity. A message format cannot vary per call, and splitting the rule into two IDs would contradict "one rule, since the fix is the same".
- `EquatableArray<T>` lives in the generator, not `src/Shared/`: only one Product needs it so far (CODING_STANDARDS, Shared source).
- The README links diagnostics by absolute GitHub URL, since it is also the nuget.org page, where relative links break.

## Open follow-ups

- A `static partial class` marked with `[Entity]` gets compiler errors in the generated part (instance members in a static class) rather than a Product diagnostic. Not in the spec's diagnostic list; raise with the maintainer as a possible new issue.
- Later tickets add the optional settings to `EntityAttribute`, `EntityDefaults`, collisions, hierarchies, and the remaining snapshots.
