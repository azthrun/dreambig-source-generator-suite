# Repo hygiene and one-time human setup

## Goal

Issue #9: Dependabot that leaves the Roslyn floor alone, rulesets blocking force-push and deletion of `main` and release tags (no PRs required), and numbered human steps for the nuget.org prefix, the Trusted Publishing policy, and committed hooks.

## Done

- `.github/dependabot.yml`: NuGet (root, Central Package Management) and GitHub Actions, weekly, one group per ecosystem; ignores `Microsoft.CodeAnalysis.*`.
- `.github/rulesets/main.json` and `release-tags.json`: ruleset bodies for `gh api .../rulesets`, kept in the repo so the applied settings are reviewable and re-appliable.
- `docs/maintainer-setup.md`: numbered steps (hooks, prefix reservation, Trusted Publishing policy, `NUGET_USER` variable, applying rulesets, checking Dependabot), each with exact location and what to send back.
- `docs/releasing.md`: one-time setup and tag permanence now point at `maintainer-setup.md`.

## Decisions

- Dependabot also ignores `Verify.XunitV3` 33+: `Directory.Packages.props` says raising it needs a licence decision, so a weekly PR for it would be noise. Flagged to the maintainer.
- Commit prefixes `chore(repo)` (NuGet) and `ci(repo)` (Actions) so Dependabot commits pass the CI commit check (`repo` scope; no `Agent-Log:`, so no body needed).
- Tag ruleset adds the `update` rule on top of `deletion` and `non_fast_forward`: a forward move of a tag is a fast-forward, which `non_fast_forward` alone would let through; release tags are meant to be permanent. Creation stays allowed.
- No bypass actors and no required status checks or PRs, per the issue. `main` targeted by explicit ref, not `~DEFAULT_BRANCH`.
- Trusted Publishing field labels taken from the nuget.org docs (2026-12-09); the docs name no policy-name, owner, or scope labels, so the steps describe those without exact labels.
- `CLAUDE.md`, `CODING_STANDARDS.md`, root `README.md` untouched (#10 owns them).

## Review

- R1: 1 issue (Trusted Publishing scopes missing); F1 added them.
- R2: 1 issue (hook step lacked the .NET SDK prerequisite and a smoke-test undo); F2 added both.
- R3: 2 issues (SDK check ran outside the clone and accepted other majors; smoke test could not tell an SDK error from a pass); F3 fixed both.
- R4 (F3's changes): no issues; loop ended clean.

## Applied

- Maintainer approved; both rulesets created with `gh api` and active: Protect main (id 29257309), Protect release tags (id 29257310).

## Follow-ups

- `global.json` SDK updates are not covered (issue asks NuGet + Actions only); Dependabot's `dotnet-sdk` ecosystem could be considered with ADR 0003 in mind.
