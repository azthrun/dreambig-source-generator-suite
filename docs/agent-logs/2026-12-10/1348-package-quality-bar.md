# Package quality bar and embedded release notes

## Goal

Every Product package meets the quality bar (#4): metadata set once, packed README and icon, SourceLink, deterministic build, `.snupkg`, package validation from 1.0.0, and the **Release notes** from `releases/v<version>.md` embedded; `new-product` creates the README and `releases/`; the scaffold-and-pack test asserts it all.

## Done

- Root `Directory.Build.props`: SourceLink group for every project (`RepositoryUrl`, `PublishRepositoryUrl`, `EmbedUntrackedSources`, `ContinuousIntegrationBuild` on GitHub Actions). `Deterministic` was already on.
- `build/Attributes.props`: package metadata (MIT expression, icon, readme, authors, copyright, project URL pointing at the Product's folder on GitHub, default description and tags) and symbols (`IncludeSymbols`, `snupkg`).
- `build/Attributes.targets`: packs `README.md` from the attributes-library folder; `_DreamBigReleaseNotes` embeds `releases/v$(PackageVersion).md`; `_DreamBigPackageValidation` turns validation on from 1.0.0 and picks the baseline.
- `build/icon.png`: placeholder package icon (generated, 256×256).
- Scaffold template: `src/<Name>/README.md` and `src/<Name>/releases/.gitkeep`.
- Tests: seam test asserts license, icon, readme, release notes (with `;` and `%`), authors, repository url + commit, Reproducible debug entry, `.snupkg` with a SourceLink map to `raw.githubusercontent.com`; a second seam test walks 0.9.0 → 1.0.0 → 1.1.0-beta.1 → 1.1.0 and proves a removed public type fails the pack with CP0001; a scaffolder test for README and `releases/`.

## Decisions

- **Release notes and validation are set in targets**, not evaluation-time properties, because the version comes from MinVer's target. Both depend on `MinVer`; release notes run before `GenerateNuspec`, validation setup before `Pack` (the SDK's `RunPackageValidation` runs after `Pack` and checks `EnablePackageValidation` at that point).
- **Baseline = nearest earlier stable tag ≥ 1.0.0**, found with `git describe --match <prefix>* --exclude <prefix>*-* --exclude <prefix><current>`. Prereleases never serve as baseline; 1.0.0 has none (0.x is not a contract) but is still validated on its own. Nearest-by-history equals previous-by-version on a linear `main`.
- **Baseline downloaded with `DownloadFile`** from the nuget.org flat container into `obj/package-validation/` and passed as `PackageValidationBaselinePath`. The SDK's `PackageValidationBaselineVersion` route adds a `PackageDownload` at evaluation (restore) time, before MinVer has run, so it can't be used. The feed is overridable via `DreamBigPackageValidationFeed`; an existing file skips the download (the test seeds it).
- A missing release-notes file is not a build error; refusing a release without notes is the release gate's job (#8).
- README is attached with `None Update` in the targets (after default globs), so a Product without README fails pack with NU5039 instead of silently shipping none.
- Icon lives in `build/` so the seam test's shared-build copy picks it up without touching `SharedBuildPaths` (keeps the #5 merge small).
- `Authors` = `Terry Chen` (repo owner's git name); change in `build/Attributes.props` if the nuget.org display should differ.
- The seam test adds an `origin` remote to its temp repo so SourceLink can build its URL map, as in a real clone.

## Follow-ups

- No `LICENSE` file at the repo root yet, although packages declare MIT.
- The icon is a placeholder; replace `build/icon.png` with a designed one when available.
- #8: the release gate, and CI must fetch full history (MinVer and the baseline lookup need tags).
