# Decide how Prereleases are versioned and where they are tagged

## Goal

The maintainer wants to publish alpha and beta versions of DreamBig.Entities to nuget.org while it is being built. Settle how Prereleases differ from stable versions and record the policy.

## Done

- Confirmed the release pipeline already supports Prereleases: any SemVer suffix in the tag makes the release a Prerelease on nuget.org and on GitHub, each Prerelease needs its own Release notes file, and package validation never uses a Prerelease as a baseline and doesn't check `1.0.0-*`.
- ADR 0011: alpha → beta → rc → stable. A first version is `1.0.0`, never `0.x`. A new Product's Prereleases may be tagged on its feature branch.
- `docs/releasing.md`: new Prereleases section. Step 2 now points to it for the feature-branch exception.
- `GLOSSARY.md`: new term **Prerelease**.
- Applied the R1 review: the stable version after a clean `rc` needs its own commit (the gate requires its Release notes in the tagged commit; for a new Product it is the merge into `main`); feature-branch Prereleases dry-run, fix, and tag on that branch, and the README row waits for stable `1.0.0`; alpha/beta may change only API added in that version, since package validation protects the previous stable's API within a major; `1.0.0` is validated without a baseline; stated the real reasons for the merge commit.
- Applied the R2 review: README "Adding a row" now says first stable version (`1.0.0`); merge `main` into the feature branch before the last `rc`; package validation covers only the attributes API, skips `1.0.0-*`, and validates new-major Prereleases without a baseline; fixes go on the branch the tag came from; split the feature-branch rules.
- Applied the R3 review: merge `main` before tagging any `rc`, not "the last" one; once an `rc` needs no fix, commit `v1.0.0.md` on top, merge the PR, and tag `1.0.0` on the merge commit; if `main` moves before the PR merges, merge it in again and tag another `rc`, or confirm the new commits change nothing the package is built from; reworded the major-version note on breaks.
- Applied the R4 review: the fallback when `main` moves before the PR merges now names what the package is built from (the Product's folders, `src/Shared`, `build/`, `Directory.*`, `global.json`, `nuget.config`) and says `1.0.0` then carries those commits but no change to the package's contents; the R3 bullet now lists that fallback too.
- Applied the first loop's R5 findings by hand (the loop had hit its last round): the list of what the package is built from now includes `global.json` (pins the SDK) and `nuget.config`, also in the release-notes `git log` command, and "no package change" became "no change to the package's contents", since SourceLink stamps the commit into the package. Then ran a second review loop.
- Second review loop, R1: rc table cell trimmed to the label's meaning, the new-Product `1.0.0` procedure moved into numbered sub-steps; the "nothing the package is built from changed since the `rc`, else another `rc`" check now applies to every stable version, written once; README says no Product has a stable release yet; ADR 0011 and this log record the decision and point to `releasing.md` for the steps.
- Second review loop, R2: ADR 0011 now exempts the stable version's Release notes from the "nothing changed since the `rc`" rule (else no stable could be tagged); `releasing.md` gives the `git diff --stat` command for that check, which must list only the new Release notes; the new-Product sub-step 3 now reads in order: merge a moved `main`, another `rc` if that changed the package's inputs, then commit `v1.0.0.md`.
- Second review loop, R3: the `git diff --stat` check in `releasing.md` now uses `version` and `rc` variables instead of hard-coded `1.2.0`/`rc.N`, so it also serves the new-Product `1.0.0` check against the last `1.0.0-rc.N`.
- Second review loop, R4: no issues, so the loop ended.

## Decisions

- Maintainer's choices (each one I recommended):
  - `1.0.0-alpha.N` over `0.x`.
  - Use all three labels: alpha, beta, rc.
  - Tag Prereleases on the Product feature branch, not on `main`.
  - Record the policy in an ADR and in `releasing.md`.
- I added one rule beyond those choices: merge the Product branch's PR with a merge commit. The repo allows squash and rebase too. Squash collapses the Product's Conventional Commits, so the release-notes `git log` commands lose their input; squash and rebase both leave the tagged Prerelease commits out of `main`'s history, so `git tag --merged` and MinVer on `main` can't see their tags.
- The work lands through a PR from `docs/prerelease-policy`, branched off `main`; the maintainer chose a PR to `main` over committing on `feat/entities`.
- ADR number 0011, not 0009: ADRs 0009 and 0010 already exist on `feat/entities`, so `main` will skip from 0008 to 0011 until that branch merges.
- A new Product's stable `1.0.0` is tagged on the merge commit into `main`, and the `rc` before any stable version must already contain everything the package is built from, else another `rc` is tagged; without that, a stable could ship code no Prerelease tested (e.g. what `main` gained since a feature branch's branch point). Steps in `docs/releasing.md`, "Prereleases".

## Open follow-ups

- When the `feat/entities` PR is ready, merge it with a merge commit.
