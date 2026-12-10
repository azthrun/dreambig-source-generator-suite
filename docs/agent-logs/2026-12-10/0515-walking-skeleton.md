# Walking skeleton: scaffold a Product that builds, tests, and packs

## Goal

Land the shared build, the `new-product` scaffolder, and the repo-tooling test project with the scaffold-and-pack test (#3).

## Done

- Shared build at the root: `global.json` (10.0.100, `latestFeature`, MTP test runner), `nuget.config` (nuget.org only), `Directory.Build.props/.targets`, `Directory.Packages.props`, `.editorconfig`, `.gitignore`, `DreamBig.SourceGeneratorSuite.slnx`.
- Role props in `build/` (Generator, Attributes, Tests, Sample), chosen from the project name, so a csproj never opts in to strictness or its role.
- `tools/new-product.cs` (file-based app) as a thin shell over `tools/RepoTooling` (validation, discovery, template, scaffolder).
- `tests/RepoTooling.Tests` (xunit.v3 4.0.4, MTP v2): rules, scaffolder, CLI, and the scaffold-and-pack seam test.

## Decisions

- **Roslyn floor 5.0.0**: the dotnet/sdk `v10.0.100` tag pins the compiler toolset at 5.0.0 (build 5.0.0-2.25515.111, branch release/dev18.0), the same branch as the `Microsoft.CodeAnalysis.CSharp` 5.0.0 NuGet package.
- `Microsoft.CodeAnalysis.Analyzers` pinned at 4.14.0: 5.x releases need a 5.3+ compiler and would not load in the 10.0.100 SDK.
- Role and Product are derived from the project name (`DreamBig.X` → attributes, `.Generator`/`.Tests`/`.Sample` → role). The Product name follows from that, so MinVer's tag prefix `DreamBig.X/v` applies to all of a Product's projects without per-project setup. Role suffixes are therefore rejected as Product names.
- The **Product short code** is stored as `<ProductShortCode>` in the attributes csproj; discovery reads it from there (the commit checker in #6 can do the same).
- Layout: `src/<Name>/` (attributes + Product docs later), `src/<Name>.Generator/`, `tests/<Name>.Tests/`, optional `samples/<Name>.Sample/`, matching the src/tests/samples folders #7's resolver maps.
- Generator packing is a `TargetsForTfmSpecificContentInPackage` target that finds the `*.Generator` ProjectReference and puts its output in `analyzers/dotnet/cs`; the reference is `ReferenceOutputAssembly="false" PrivateAssets="all"`, so it is neither compiled against nor a nuspec dependency.
- `GenerateDocumentationFile` is on everywhere because IDE0005 only runs in the build with it; CS1591 is suppressed except in attributes libraries.
- NuGet audit warnings (NU1901–NU1904) stay warnings, not errors, so a newly published advisory can't break unrelated builds; Dependabot (#9) handles them.
- The file-based app sets `PublishAot=false`: the default AOT pulls `Microsoft.DotNet.ILCompiler`, which had an advisory.
- `new-product` passes absolute project paths to `dotnet sln add`: with relative paths a symlinked root (macOS `/var` → `/private/var`) produced broken solution entries.
- The scaffold-and-pack test copies an explicit list of shared build files into a temp git repo with a fresh solution (copying the real solution would recurse into the repo-tooling tests), tags `DreamBig.ScaffoldProbe/v1.2.3`, and asserts the package file name carries that version. It also drops an internal type into `src/Shared/` and checks it lands non-public in the packed generator (ADR 0006), and runs `dotnet format --verify-no-changes` on the scaffold.
- Scaffolded generator and test are deliberately minimal placeholders; the conventions (FAWMN pipeline, hint names, diagnostics, Verify) belong to #5. Package metadata, README, and symbols belong to #4.
- `ScaffoldAndPackTests` and `NewProductCliTests` share the non-parallel xunit collection `NewProductToolGroup`: both run `dotnet run --file tools/new-product.cs`, which builds into one runfile cache dir and rebuilds `tools/RepoTooling` via `#:project`; in parallel they collided on locked build files.
- Abandoned: a `#:include`-style shared source file for the tool core; .NET 10 file-based apps support `#:project`, so the core is a normal class library.

## Review

Review loop: R1 found flaky parallel `dotnet run --file` builds and a crash on 2+ `.slnx` files (fixed in F1); R2 found a missing `tag.gpgSign=false` guard in the seam test (fixed in F2); R3 clean.

## Follow-ups

- #4: pack currently warns "missing a readme"; README, metadata, symbols, release notes.
- #5: real generator/test conventions in the template.
- #6: the commit checker can reuse `ExistingProducts.Discover` for known short codes.
- #7: `ScaffoldAndPackTests.SharedBuildPaths` mirrors what the resolver should treat as "shared config → all Products".
