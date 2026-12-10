# Release workflow with the release-notes gate

## Goal

#8: pushing `DreamBig.<Product>/v<semver>` releases exactly that Product. A tested release-notes gate, a GitHub Actions workflow that builds/tests/packs only the tagged Product, publishes via NuGet Trusted Publishing (ADR 0005), creates a GitHub Release with the notes, keeps packages as 1-day artifacts; verified by a dry run; release-notes drafting documented.

## Done

- `tools/RepoTooling/Release/`: `ReleaseTag` (parse tag into Product + SemVer version, prerelease flag) and `ReleaseGate` (pure; reads the repo through a delegate; returns a `ReleasePlan` or every reason). Plan renders as `$GITHUB_OUTPUT` lines.
- `tools/release-gate.cs`: thin shell over the working tree; exit 0/1/2; appends the plan to `$GITHUB_OUTPUT` when set.
- `.github/workflows/release.yml`: `build` job (contents: read): checkout (fetch-depth 0), gate, build, test, pack, version check, upload artifact (1 day), step summary. `publish` job (push only; contents: write, id-token: write): checkout + setup-dotnet (global.json SDK for `dotnet nuget push`), download artifact, `NuGet/login`, `dotnet nuget push --skip-duplicate`, `gh release create` (`--prerelease` for prereleases; skipped when the release exists).
- Tests: `ReleaseGateTests` (parsing and gate rules), `ReleaseGateCliTests` (tool in a temp repo, `$GITHUB_OUTPUT`), `ReleaseWorkflowTests` (text checks on the workflow: trigger, no `secrets.`, id-token only in `publish`, publish only on push, 1-day retention).
- `docs/releasing.md`: what the workflow does, how to release, failure recovery, drafting notes from scoped commits, one-time setup pointers.

## Decisions

- **Notes path** `src/<Product>/releases/v<version>.md`, the same file the pack embeds (#4). A prerelease needs its own file; empty/whitespace notes fail. The gate also requires the Product's tests project (a release must be tested) and reports all problems at once, except a malformed tag or unknown Product, which stop early.
- **Build metadata in tags is rejected**: NuGet drops `+...` from package versions, so package, notes file, and tag would disagree. Leading zeros and other non-SemVer versions are rejected (semver.org's regex).
- **"Only that Product"**: build its tests project (pulls attributes + generator) and sample if present, test with `--no-build`, pack the attributes library. Paths come from the gate's plan, not the solution, so other Products are never built (dry run proved it with a second Product that doesn't compile).
- **Package version check after pack**: `<Product>.<version>.nupkg` and `.snupkg` must exist, catching a checkout that isn't the tag.
- **Two jobs**: tests run without OIDC or write permissions; only `publish` gets `id-token: write`/`contents: write`. Workflow-level `permissions: {}`.
- **Dry run = `workflow_dispatch`**, never publishes (no input to turn publishing on: a real release is only a tag push, re-runs use "Re-run failed jobs"). It checks out the chosen branch's commit, not the tag, so a version can be checked before it's tagged; a step sets `MinVerVersionOverride` via `$GITHUB_ENV` (MSBuild reads env vars as properties) so the package gets the tag's version. Abandoned first cut: dispatch on an existing tag only, which can't dry-run anything before the irreversible tag push.
- **`vars.NUGET_USER`** for `NuGet/login`'s required `user` (a name, not a secret); no environment on the Trusted Publishing policy. Setting both is #9's human step.
- **Re-runs are idempotent**: `--skip-duplicate` on push; the release step skips an existing GitHub Release.
- Every action pinned to a full commit SHA with a `# vX.Y.Z` comment (checkout v7.0.1, setup-dotnet v6.1.0, upload-artifact v7.0.2, download-artifact v8.0.2, NuGet/login v1.2.0), not a mutable major tag: the publish job holds `id-token: write`, and a moved tag of third-party `NuGet/login` could mint a publish token. Dependabot (#9) updates the SHAs and comments.
- Workflow tests are text checks (no YAML library, to keep `Directory.Packages.props` untouched for the #7 merge); CRLF-normalised.
- No shared files edited (only new files), to keep the merge with #7 trivial.

## Dry run

No `act`/Docker on this machine, so a throwaway Ruby runner (outside the repo) executed the workflow's jobs from the YAML: real `run` scripts under `bash -eo pipefail` with GitHub-style `GITHUB_OUTPUT`/`GITHUB_ENV`, expressions substituted, `actions/*` simulated (git clone/checkout, artifact copy), `NuGet/login` faked, `nuget push` pointed at a local folder feed instead of nuget.org, `gh` stubbed. Temp repo: scaffolded `DreamBig.DryRun` (+ sample) and a broken `DreamBig.Other`. Results:

1. Push `v0.1.0-beta.1` without notes: gate fails, nothing built.
2. Dispatch `v0.1.0-beta.2` (tag exists): build/test/pack OK, artifact `DreamBig.DryRun-0.1.0-beta.2` (1 day), publish job skipped, summary says dry run.
3. Push `v1.0.0`: `DreamBig.Other` (doesn't compile) untouched; packed, release notes embedded in the nuspec; pushed to the local feed; `gh release create ... --verify-tag --title "DreamBig.DryRun 1.0.0" --notes-file src/DreamBig.DryRun/releases/v1.0.0.md`.
4. Push `v0.1.0-beta.2`: `gh release create ... --prerelease`.
5. Dispatch `v1.1.0` on an untagged commit: failed at pack, as designed, because package validation downloads the 1.0.0 baseline from nuget.org, which this fake Product doesn't have (documented in `docs/releasing.md`).
6. Dispatch `v0.2.0` on an untagged commit: packed as `0.2.0` through `MinVerVersionOverride`.

Not verifiable locally: the real OIDC exchange, nuget.org accepting the `.snupkg` alongside (a folder feed ignores symbols), and GitHub's tag filter. They need the #9 setup and a first real tag. The simulator also faked:

- real `actions/*` behaviour: tag checkout, artifact upload/download across jobs and on re-runs;
- GitHub's expression evaluation (expressions were substituted by the runner, not evaluated by GitHub);
- `GITHUB_ENV` handling on a real runner.

## Review

- R1: 4 issues (prerelease previous-tag sort, no setup-dotnet in publish, re-run after artifact expiry, ruleset claim + >3 tags push gotcha); fixed in F1.
- R2: 4 issues (SHA-pin actions, local gate reads working tree, transient-failure recovery, dry-run coverage gaps); fixed in F2.
- R3 (F2 changes only): 2 low doc issues (dry run authoritative vs optional and branch tip vs tagged commit; header comment on dispatch runs); fixed in F3.
- R4 (F3 changes only): no issues; loop ended clean.

## Follow-ups

- #9: Trusted Publishing policy (workflow `release.yml`, no environment), repository variable `NUGET_USER`, ruleset protecting `DreamBig.*/v*` tags.
- The workflow doesn't require the tagged commit to be on `main`; add a check if that should be enforced.
- No Product exists yet, so the workflow has never run on GitHub: once the first Product lands, run a real dry run (**Actions** → **Release** → **Run workflow**) before its first tag push.
