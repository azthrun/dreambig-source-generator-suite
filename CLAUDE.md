## Where things are

- **Writing or reviewing code**: `CODING_STANDARDS.md` holds the judgement rules; build config, analyzers, the hooks, and CI enforce the rest.
- **Terms**: `GLOSSARY.md`. Use its terms and avoid the synonyms it lists.
- **Decisions**: `docs/adr/`. Read the ADRs your change touches; flag a change that contradicts one rather than overriding it.
- **New Product**: `dotnet run tools/new-product.cs -- --name DreamBig.<Name> --code <CODE> [--sample]`; never lay one out by hand.
- **Releasing**: `docs/releasing.md`.

## Agent skills

- **Issue tracker**: GitHub Issues for azthrun/dreambig-source-generator-suite, via `gh`. See `docs/agents/issue-tracker.md`.
- **Triage labels**: the default five. See `docs/agents/triage-labels.md`.
- **Domain docs**: single-context. See `docs/agents/domain.md`.

## Agent log

Every session that changes the repo writes one **Agent log** (ADR 0007):

- Path: `docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md`, date and time in UTC at session start.
- Content: goal, what was done, decisions and abandoned approaches, open follow-ups. Git already records the diff and the files touched; the log records the why.
- Commit it with the work: add it in the session's first commit, update it in each later one, so every commit's `Agent-Log:` trailer names a log covering that commit.

## Secrets

- Never commit a secret; read it from environment variables, CI secrets/OIDC, or a vault (ADR 0008; rules in `CODING_STANDARDS.md`, Secrets).
- Never use `--no-verify` to get past the `pre-commit` secret scan (other uses: `.githooks/README.md`).
- A secret that was ever pushed is leaked: stop and tell the maintainer to rotate it.

## Commits

```
<type>(<scope>): <summary>

<body: why the change was made>

Refs: #<issue>
Agent-Log: <path of this session's Agent log>
```

- Header: Conventional Commits. Scope is a **Product short code** for work inside one Product, else `repo`.
- Body: always present.
- `Refs:` when the work belongs to an issue; `Agent-Log:` always.
- The `commit-msg` hook checks the header, and the body and Agent log only when `Agent-Log:` is present; it does not require `Refs:` or `Agent-Log:`. Enable the hooks (`commit-msg`, `pre-commit`) once per clone: if `git config core.hooksPath` prints nothing, run `git config core.hooksPath .githooks`. `pre-commit` needs gitleaks installed. Details in `.githooks/README.md`.
