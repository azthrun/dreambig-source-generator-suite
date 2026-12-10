## Where things are

- **Writing or reviewing code**: `CODING_STANDARDS.md` holds the judgement rules; build config, analyzers, the hook, and CI enforce the rest.
- **Terms**: `GLOSSARY.md`. Use its terms (**Product**, **Consumer**, **Product short code**, **Release notes**, **Agent log**) and avoid the synonyms it lists.
- **Decisions**: `docs/adr/`. Read the ADRs your change touches; flag a change that contradicts one rather than overriding it.
- **New Product**: `dotnet run tools/new-product.cs -- --name DreamBig.<Name> --code <CODE> [--sample]`; never lay one out by hand.
- **Releasing**: `docs/releasing.md`.
- **Issues, triage labels, domain docs**: `docs/agents/`. Issues live in GitHub Issues for azthrun/dreambig-source-generator-suite, via `gh`.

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
- The `commit-msg` hook checks all of this once the clone's `core.hooksPath` points at `.githooks`; if `git config core.hooksPath` prints nothing, run `git config core.hooksPath .githooks`. Details in `.githooks/README.md`.
