# Prereleases run alpha, beta, rc before a stable version, and a new Product's may be tagged on its feature branch

A **Product** reaches each stable version through optional **Prereleases** of that same version: `X.Y.Z-alpha.N`, then `X.Y.Z-beta.N`, then `X.Y.Z-rc.N`, then `X.Y.Z`. The labels mean:

- `alpha`: features may be missing, and API added in this version is still changing.
- `beta`: features are complete, and API added in this version may still change.
- `rc`: only bug fixes. With none found, the stable version ships the same code plus its Release notes.

The previous stable version's API stays protected throughout: package validation compares every Prerelease of a later version in the same major (e.g. `1.2.0-beta.1` against `1.1.0`) and fails a break. Only Prereleases of a new major can break it. Package validation covers only the attributes API; a break in the generated code is caught by no check (`CODING_STANDARDS.md`, "Breaking changes").

A Product's first version is `1.0.0`, preceded by `1.0.0-alpha.N` and so on, never `0.x`. SemVer counts every `1.0.0-*` as before 1.0, so package validation leaves their API free to change; `1.0.0` itself is validated on its own, and compatibility checks against a baseline start with the versions after it.

The `rc` before a stable version must already contain everything the package is built from (the Product's folders, `src/Shared`, `build/`, `Directory.*`, `global.json`, `nuget.config`); if any of it changed since, except the stable version's Release notes, another `rc` is tagged. So the stable package differs from that `rc` only in its metadata, not its contents.

A new Product is developed on its own feature branch until its first stable version. Its Prereleases may be tagged on that branch. Every stable version is tagged on `main`; a new Product's `1.0.0` on the merge commit of its feature branch. The steps are in `docs/releasing.md`, "Prereleases". The feature branch merges with a merge commit, not squashed or rebased:

- Squashing collapses the Product's Conventional Commits into one, so the release-notes `git log` commands lose their input.
- Squashing or rebasing leaves the tagged Prerelease commits out of `main`'s history, so `git tag --merged` and MinVer on `main` can't see their tags.

## Considered Options

- **`0.x.y` versions before 1.0**: rejected. Package validation treats `0.x` and `1.0.0-*` the same way. Prerelease labels also tell a Consumer how close the first stable version is, and NuGet hides them unless the Consumer opts in.
- **Land every Prerelease on `main` first**: rejected for new Products. It would put unfinished Product work on `main`, which the per-Product feature branch is there to prevent.
