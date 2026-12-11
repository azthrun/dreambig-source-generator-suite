# Releasing a Product

Each **Product** is versioned and released on its own (ADR 0004). Pushing a tag `DreamBig.<Product>/v<semver>` runs [`.github/workflows/release.yml`](../.github/workflows/release.yml) for that Product alone:

1. **Release-notes gate** (`tools/release-gate.cs`): the tag must name an existing Product with a tests project, and the tagged commit must have non-empty **Release notes** at `src/<Product>/releases/v<version>.md`. Prereleases need their own file (`v1.2.0-beta.1.md`); the notes of `1.2.0` don't cover them. Build metadata (`+...`) is not allowed in release tags.
2. **Build, test, pack** only that Product: its tests project (which builds the attributes library and generator), its sample if it has one, then `dotnet pack` of the attributes library. The package must come out as exactly the tag's version.
3. **Artifacts**: the `.nupkg` and `.snupkg` are uploaded as a workflow artifact kept for 1 day.
4. **Publish** to nuget.org through Trusted Publishing (ADR 0005): GitHub OIDC is exchanged for a short-lived key; no NuGet API key exists in the repo. A prerelease version is listed as a prerelease.
5. **GitHub Release** for the tag, titled `<Product> <version>`, with the Release notes as its text, marked as a prerelease for prerelease versions.

Steps 4 and 5 run in a separate job that alone has `id-token: write` and `contents: write`.

## Release a version

1. Draft the Release notes (next section) into `src/<Product>/releases/v<version>.md`.
2. Commit them, e.g. `docs(FOO): add release notes for 1.2.0`, and land the commit on `main`. A new Product's **Prereleases** may stay on its feature branch instead (see [Prereleases](#prereleases)).
3. Check the commit you are about to tag, from the repo root of a clean checkout of that commit (`git status --porcelain` prints nothing):

   ```bash
   dotnet run --file tools/release-gate.cs -- DreamBig.Foo/v1.2.0
   ```

   The gate reads the working tree, so uncommitted or untracked notes would pass here but not in the workflow. The Actions dry run (step 4) checks the committed tree of the chosen branch's tip, so it is the authoritative check when that tip is the commit you will tag.

4. Optional dry run on GitHub: **Actions** → **Release** → **Run workflow**, pick the branch (normally `main`), enter the tag (`DreamBig.Foo/v1.2.0`; it need not exist yet). The run gates, builds, tests, and packs the branch's tip as that version and uploads the packages; it publishes nothing and creates no GitHub Release. Tag that same commit in step 5. Skipping the dry run means relying on the local gate of step 3 alone.
5. Tag the commit and push the tag:

   ```bash
   git tag DreamBig.Foo/v1.2.0 <commit>
   ```

   ```bash
   git push origin DreamBig.Foo/v1.2.0
   ```

6. Watch the **Release** run under **Actions**. When it is green the package is on nuget.org (indexing takes a few minutes) and the GitHub Release exists.
7. For a Product's first stable version (`1.0.0`, on `main`), once the run is green, add its row to the Product table in the root `README.md` (see "Adding a row" there).

Release tags are permanent (a ruleset blocks deleting or moving them, [`maintainer-setup.md`](maintainer-setup.md) step 5), so run step 3 before pushing a tag. Push release tags one at a time, never with `git push --tags`: GitHub creates no push events when more than 3 tags are pushed at once, so no release would run. If a run fails:

- **Gate, build, test, or pack failed** (nothing was published):
  - Transient cause (network, the nuget.org baseline download, a runner fault): **Re-run failed jobs** on the same tag.
  - Real defect (missing notes, failing tests, a bad package): fix it on the branch the tag came from (normally `main`) and release the next version; don't reuse the tag.
- **Publish or GitHub Release failed** (e.g. nuget.org was down): within a day, **Re-run failed jobs** on the run; it reuses the uploaded packages. After the 1-day artifact has expired that fails, so use **Re-run all jobs**, which gates, builds, tests, and packs the tag again. Either way `--skip-duplicate` skips packages already pushed and the release step leaves an existing GitHub Release as it is.

A dry run of a version from 1.0.0 on downloads its package-validation baseline (the previous stable version of the same major) from nuget.org, so that version must be published.

## Prereleases

A stable version may be preceded by **Prereleases** of the same number, in this order (ADR 0011). Each is optional:

| Tag | Meaning |
| --- | --- |
| `DreamBig.Foo/v1.2.0-alpha.N` | Features may be missing; API added in this version still changing |
| `DreamBig.Foo/v1.2.0-beta.N` | Features complete; API added in this version may still change |
| `DreamBig.Foo/v1.2.0-rc.N` | Only bug fixes. With none found, `v1.2.0` ships the same code plus its Release notes |

- Release them the same way as a stable version (steps above; step 7 waits for the stable version). Each needs its own Release notes file, e.g. `v1.2.0-beta.1.md`.
- Before tagging a stable version after an `rc`, check that nothing the package is built from (the Product's folders, `src/Shared`, `build/`, `Directory.*`, `global.json`, `nuget.config`) changed since that `rc` except the new Release notes; otherwise tag another `rc`. The stable package then differs from the `rc` only in its metadata (Release notes, version, SourceLink commit), not its contents. With `product` set as in [Draft Release notes](#draft-release-notes-from-the-products-commits), `version` the stable version and `rc` the number of the last `rc`, on the commit to tag, this must list only `src/$product/releases/v$version.md`:

  ```bash
  version=1.2.0 rc=1
  git diff --stat "$product/v$version-rc.$rc" HEAD -- "src/$product" "src/$product.Generator" "tests/$product.Tests" "samples/$product.Sample" src/Shared build Directory.Build.props Directory.Build.targets Directory.Packages.props global.json nuget.config
  ```

- Number from 1 and always put a dot before the number: `beta.10` sorts above `beta.2`, but `beta10` sorts below `beta2`.
- A published version can't be deleted from nuget.org, only unlisted, and release tags are permanent. If a Prerelease is bad, release the next number.
- The previous stable version's API stays protected: package validation checks `1.2.0-beta.1` against `1.1.0` and fails a break (a break needs a new major). It covers only the attributes API; generated-code breaks are caught by no check (`CODING_STANDARDS.md`, "Breaking changes").
- A Product's first version is `1.0.0`, never `0.x`. Its Prereleases are `1.0.0-alpha.1` and so on. Package validation skips `1.0.0-*`, so their API may change freely until `1.0.0`. A new major's Prereleases (`2.0.0-*`) are validated on their own but have no baseline, so their API may change freely too.
- **New Product on a feature branch**:
  - Its Prereleases may be tagged on the feature branch: pick it in the dry run (step 4), tag a commit on it, and fix a failed release there.
  - The stable `1.0.0` is tagged on `main`, on the merge commit of the branch's PR:
    1. Merge `main` into the feature branch.
    2. Tag an `rc` on the feature branch.
    3. Once that `rc` needs no fix: if `main` moved, merge it in; if that changed anything the package is built from, tag another `rc` and repeat this step. Then commit `v1.0.0.md`.
    4. Merge the PR with a merge commit.
    5. Dry-run (step 4) and tag `v1.0.0` on the merge commit, after the `git diff` check above against the last `rc`.
  - Only then add the README row (step 7), since its badge shows stable versions only.
  - Merge the branch's PR with a **merge commit**, not squash or rebase. Squashing collapses the Product's commits, so the release-notes commands below lose their input; squashing or rebasing leaves the tagged Prerelease commits out of `main`'s history, so `git tag --merged` and MinVer on `main` can't see their tags.
- Consumers see a Prerelease only when they opt in: "Include prerelease" in the NuGet UI, `dotnet add package <id> --prerelease`, or an explicit version.

## Draft Release notes from the Product's commits

Release notes are for Consumers: what changed for them in this version, not how. Start from the commits since the Product's previous release. Set the Product and its **Product short code**:

```bash
product=DreamBig.Foo code=FOO
```

Find the previous release tag reachable from `HEAD`. For a stable version, compare with the previous stable version, so the notes cover everything its prereleases added:

```bash
prev=$(git -c versionsort.suffix=- tag --merged HEAD --list "$product/v*" --sort=-version:refname | grep -v -e '-' | head -n 1)
```

For a prerelease, compare with the previous tag of any kind (`versionsort.suffix=-` sorts `1.2.0-beta.1` below `1.2.0`):

```bash
prev=$(git -c versionsort.suffix=- tag --merged HEAD --list "$product/v*" --sort=-version:refname | head -n 1)
```

List the commits scoped to the Product (`<type>(FOO): ...`; an empty `prev`, for the first release, lists all of history):

```bash
git log --no-merges --format='%h %s' ${prev:+$prev..}HEAD | grep -E "^[0-9a-f]+ [a-z]+\($code\)!?: "
```

Then commits under the Product's folders that carry another scope, such as `repo`:

```bash
git log --no-merges --format='%h %s' ${prev:+$prev..}HEAD -- "src/$product" "src/$product.Generator" "tests/$product.Tests" "samples/$product.Sample"
```

Shared code compiled into the generator (`src/Shared`, ADR 0006) and the shared build (`build/`, `Directory.*`, `global.json`, `nuget.config`) can change a package without touching the Product's folders; check those too:

```bash
git log --no-merges --format='%h %s' ${prev:+$prev..}HEAD -- src/Shared build Directory.Build.props Directory.Build.targets Directory.Packages.props global.json nuget.config
```

Keep only what a Consumer notices: `feat` → added, `fix` → fixed, `!` → breaking (say what to change), `perf` → faster, new or changed diagnostics. Leave out `test`, `ci`, `docs`, `refactor`, `style`, and `chore` commits unless they change the package. A suggested shape:

```markdown
## Breaking changes

- ...

## Added

- ...

## Fixed

- ...
```

The same text is embedded in the package (shown on nuget.org) and becomes the GitHub Release body.

## One-time setup

Publishing needs, once per repo (step by step in [`maintainer-setup.md`](maintainer-setup.md), steps 3-4; step 2, reserving the `DreamBig.` prefix, is optional):

- A Trusted Publishing policy on nuget.org for repository `azthrun/dreambig-source-generator-suite`, workflow file `release.yml`, no environment, scoped to push new packages and new versions for `DreamBig.*` (a Product's first release is a new package ID).
- A repository variable (not a secret) `NUGET_USER` holding the nuget.org account name that owns the policy; `NuGet/login` needs it.

Until then a pushed tag fails at the NuGet login step, after the packages are built and uploaded; nothing is published.
