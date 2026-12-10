# Package quality bar and embedded release notes

## Goal

Every Product package meets the quality bar (#4): metadata set once, packed README and icon, SourceLink, deterministic build, `.snupkg`, package validation from 1.0.0, and the **Release notes** from `releases/v<version>.md` embedded; `new-product` creates the README and `releases/`; the scaffold-and-pack test asserts it all.

## Done

- Root `Directory.Build.props`: SourceLink group for every project (`RepositoryUrl`, `PublishRepositoryUrl`, `EmbedUntrackedSources`, `ContinuousIntegrationBuild` on GitHub Actions). `Deterministic` was already on.
- `build/Attributes.props`: package metadata (MIT expression, icon, readme, authors, copyright, project URL pointing at the Product's folder on GitHub, default description and tags) and symbols (`IncludeSymbols`, `snupkg`).
- `build/Attributes.targets`: packs `README.md` from the attributes-library folder; `_DreamBigReleaseNotes` embeds `releases/v$(PackageVersion).md`; `_DreamBigPackageValidation` turns validation on from 1.0.0 and picks the baseline.
- `build/icon.png`: placeholder package icon (generated, 256×256).
- Scaffold template: `src/<Name>/README.md` and `src/<Name>/releases/.gitkeep`.
- Tests: seam test asserts license, icon, readme, release notes (with `;` and `%`), authors, repository url + commit, Reproducible debug entry, `.snupkg` with a SourceLink map to `raw.githubusercontent.com`; a second seam test walks 0.9.0 → 1.0.0-rc.1 → 1.0.0 → 1.1.0-beta.1 → 1.1.0 → 1.0.1 → 1.2.0 → 2.0.0-beta.1 against a local flat-container feed (HttpListener) and proves the baseline rule, a missing-baseline error, a removed public type failing the pack with CP0001, and the shallow-clone error; a scaffolder test for README and `releases/`.

## Decisions

- **Release notes and validation are set in targets**, not evaluation-time properties, because the version comes from MinVer's target. Both depend on `MinVer`; release notes run before `GenerateNuspec`, validation setup before `Pack` (the SDK's `RunPackageValidation` runs after `Pack` and checks `EnablePackageValidation` at that point).
- **Validation off before 1.0.0, 1.0.0 prereleases included** (SemVer: 1.0.0-rc.1 precedes 1.0.0). On for 1.0.0 and everything above, prereleases such as 1.1.0-beta.1 or 2.0.0-beta.1 included.
- **Baseline = highest stable tag of the same major, strictly below the release part of the version being packed**, from `git tag --merged HEAD --list "<prefix><major>.*" --sort=-version:refname`. Replaced the first cut's `git describe` (nearest by history), which picks 1.0.1 over 1.1.0 once a hotfix tag lands after 1.1.0. A different major has no baseline, since a major bump may break the API; an intentional break within a major needs a committed `CompatibilitySuppressions.xml` (`-p:ApiCompatGenerateSuppressionFile=true`). Prereleases never serve as baseline; 1.0.0 has none but is still validated on its own. The first listed candidate is taken (an MSBuild property-batching "max" did not see its own updates between buckets).
- **Shallow clone or git failure is an error** while validation is on, rather than silently validating without a baseline; CI needs `fetch-depth: 0`.
- **Baseline downloaded with `DownloadFile`** from the nuget.org flat container into `obj/package-validation/` and passed as `PackageValidationBaselinePath`. The SDK's `PackageValidationBaselineVersion` route adds a `PackageDownload` at evaluation (restore) time, before MinVer has run, so it can't be used. The feed is overridable via `DreamBigPackageValidationFeed`; an existing file skips the download. Downloads retry 3 times and land in a fresh temp folder, moved into place only on success, so a partial file is never cached. A failed download (e.g. 404 because the prior version was never published) stays a hard error naming the URL and the override.
- **Release-notes pack-input marker**: `GenerateNuspec` is incremental on `@(NuGetPackInput)`, which doesn't include the notes file, so a notes-only edit didn't repack. `_DreamBigReleaseNotes` writes `obj/.../dreambig-release-notes.hash` (version + `StableStringHash` of the notes, `WriteOnlyWhenDifferent`) and adds it to `NuGetPackInput`; a marker, rather than the notes file itself, also catches the file being deleted. Its `BeforeTargets="GenerateNuspec"` runs after `_CalculateInputsOutputsForPack` and before the up-to-date check.
- **Generator symbols** ship in the `.snupkg` at `analyzers/dotnet/cs/<Product>.Generator.pdb` via `TargetsForTfmSpecificDebugSymbolsInPackage` (`TfmSpecificDebugSymbolsFile` with `TargetFramework` and `TargetPath`). NuGet places symbol files relative to `lib/<tfm>/`, so `TargetPath` is `../../analyzers/dotnet/cs/<file>.pdb`. Packing the PDB as a `TfmSpecificPackageFile` instead was tried and rejected: it also lands in the `.nupkg`.
- **git output parsing**: `ConsoleToMSBuild` captures stderr too, so the shallow check looks for a line exactly `true`/`false` (none is a failure); the tag listing already only accepts lines starting with the tag prefix.
- A missing release-notes file is not a build error; refusing a release without notes is the release gate's job (#8).
- README is attached with `None Update` in the targets (after default globs), so a Product without README fails pack with NU5039 instead of silently shipping none.
- Icon lives in `build/` so the seam test's shared-build copy picks it up without touching `SharedBuildPaths` (keeps the #5 merge small).
- `Authors` = `Terry Chen` (repo owner's git name); change in `build/Attributes.props` if the nuget.org display should differ.
- The seam test adds an `origin` remote to its temp repo so SourceLink can build its URL map, as in a real clone.

## Follow-ups

- No `LICENSE` file at the repo root yet, although packages declare MIT.
- The icon is a placeholder; replace `build/icon.png` with a designed one when available.
- #8: the release gate, and CI must fetch full history (MinVer and the baseline lookup need tags).

## Review

- R1: 7 issues (shallow clone, download robustness, major bumps, nearest-vs-highest, 1.0.0 prereleases, untested download path, untracked LICENSE follow-up); fixed in F1 except LICENSE, filed as an issue.
- R2: 4 issues (release-notes edits not repacking, generator PDB missing from .snupkg, shallow check fooled by git stderr, racy/Windows-unfriendly test feed port); fixed in F2.
- R3 (F2 changes only): no issues; loop ended.
