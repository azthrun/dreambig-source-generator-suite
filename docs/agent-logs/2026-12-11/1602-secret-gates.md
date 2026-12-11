# Gate secrets out of the repo

## Goal

The maintainer wants the repo provably secret-free, with every secret coming from environment variables or a vault. Before this session the only gate was GitHub's server-side secret scanning with push protection, which knows provider token formats only and acts at push time.

## Done

- Scanned the full history with gitleaks 8.30.1: 28 commits, no leaks.
- `.githooks/pre-commit`: runs gitleaks on staged changes (redacted, verbose findings, quiet when clean); rejects the commit with install instructions when gitleaks is missing.
- CI: a `secrets` job installs gitleaks at a pinned version and SHA-256 and scans every commit in `BASE_SHA..HEAD_SHA`, on every change including docs-only ones; `ci-ok` requires it.
- `.gitignore`: env files (keeping `.env.example`), certificate and key files, `secrets.json`, local appsettings.
- ADR 0008, a Secrets section in `CLAUDE.md` and `CODING_STANDARDS.md`, the hook README, and the gitleaks prerequisite in `docs/maintainer-setup.md` step 1.
- Review fixes: the CI scan validates `BASE_SHA..HEAD_SHA` with `git rev-list` first, since gitleaks exits 0 on an invalid range and would scan nothing; it passes `--remerge-diff` so merge commits (conflict resolutions) are scanned too, both checked in a temp repo. Docs made consistent: `--no-verify` advice in the hook README now requires a manual gitleaks run first, `CLAUDE.md` names both hooks and points its Secrets section at ADR 0008, gitleaks is its own sub-step with a smoke-test branch in `docs/maintainer-setup.md`, ADR 0008 states the real push-protection limits, and `.gitignore` covers `.claude/settings.local.json` and `appsettings.local.json`.
- Second review fixes: root `README.md` Contributing lists gitleaks as a prerequisite, `CLAUDE.md` Secrets trimmed to three bullets (where secrets come from, no `--no-verify` past the scan, stop and have a pushed secret rotated), ADR 0008 records the rejected `gitleaks/gitleaks-action`, `CODING_STANDARDS.md` forbids a `.gitleaks.toml` that loosens the default rules, and the hook README warns that GUI git clients may not have Homebrew's bin dir on `PATH`.
- CI fix after the first push: `CommitMsgHookTests` copied the whole `.githooks` folder into its temp repo, so the new `pre-commit` hook ran there and, with no gitleaks on the CI runner, blocked the test's setup commit. The test now copies only `.githooks/commit-msg`, the hook it exercises. Verified with gitleaks hidden from PATH: 175/175 pass.

## Decisions

- gitleaks over a custom scanner in `tools/`: secret patterns are a specialty and its rules are maintained upstream.
- The hook fails when gitleaks is missing rather than passing, so no clone skips the scan silently; CI still catches `--no-verify` and web edits.
- CI downloads the release binary with a pinned checksum instead of `gitleaks/gitleaks-action`, to avoid a third-party action with token access; Dependabot will not bump it.
- CI scans each new commit, not only the final tree: a secret added and removed within a PR is still in history.
- Abandoned: tried enabling GitHub secret scanning for non-provider patterns and validity checks: the API accepted the request but both stay disabled, since GitHub offers them only with GitHub Secret Protection, which this personal repo doesn't have. Provider-pattern scanning and push protection stay on; gitleaks covers generic secrets locally and in CI.

## Open follow-ups

- None.
