# No secrets in the repo, enforced by gitleaks locally and in CI

Secrets never enter the repository: code, tests, and workflows read them from environment variables, CI secrets or OIDC (ADR 0005), or a vault. Three layers enforce it: a committed `pre-commit` hook runs gitleaks on staged changes, a CI job runs gitleaks over every commit a PR or push adds (so `--no-verify` and web edits are still caught before merge), and GitHub secret scanning with push protection blocks known provider tokens on the server. A secret is leaked the moment it is pushed to this public repo, and history rewrites do not un-leak it, so the checks run before the push rather than relying on cleanup after.

## Considered Options

- **GitHub push protection alone**: rejected; it only knows provider token formats. Scanning for generic, non-provider patterns needs paid GitHub Secret Protection, which this personal repo doesn't have: enabling it was tried and the setting stayed disabled.
- **A custom scanner in `tools/`**: rejected; maintaining secret patterns is a specialty, and gitleaks' rule set is broader and kept current.
- **`gitleaks/gitleaks-action` in CI**: rejected to avoid a third-party action with token access. CI downloads the gitleaks release binary at a pinned version and verifies its checksum instead, which is why Dependabot doesn't bump it.
- **Hook that passes when gitleaks is missing**: rejected; a clone without gitleaks would skip the scan silently. The hook fails instead, making gitleaks a prerequisite like the .NET SDK.

## Consequences

- Every clone with hooks enabled needs gitleaks installed.
- The CI gitleaks version and checksum are pinned in `ci.yml` and are not bumped by Dependabot; update them by hand.
