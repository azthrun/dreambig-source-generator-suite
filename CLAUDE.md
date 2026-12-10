## Agent log

Every session that changes the repo writes one **Agent log** (ADR 0007):

- Path: `docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md`, date and time in UTC at session start.
- Content: goal, what was done, decisions and abandoned approaches, open follow-ups. Git already records the diff and the files touched; the log records the why.
- Commit it with the work: add it in the session's first commit, update it in each later one, so every commit's `Agent-Log:` trailer names a log covering that commit.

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
- A `commit-msg` hook checks the header, and the body and Agent log when `Agent-Log:` is present; enable it once per clone with `git config core.hooksPath .githooks` (see `.githooks/README.md`).

## Agent skills

### Issue tracker

Issues are tracked in GitHub Issues for azthrun/dreambig-source-generator-suite, using the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Uses the default triage labels (needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root. Use `GLOSSARY.md` terms; read the ADRs in `docs/adr/` that touch your change. See `docs/agents/domain.md`.
