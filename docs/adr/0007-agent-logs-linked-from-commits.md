# Agent work is logged per session and linked from commits

Every coding-agent session that changes the repo writes an **Agent log** at `docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md` (UTC) and commits it with the work. Agent commits carry an `Agent-Log:` trailer naming that file and a body explaining why; a committed `commit-msg` hook and a CI check on PR commits enforce this, plus Conventional Commits headers on every commit. Git records what changed; the log records why and what was tried, which is otherwise lost when the session ends.

## Considered Options

- **One log file per day**: rejected; parallel sessions on separate branches would conflict on every merge.
- **Per-Product logs**: rejected; much agent work (CI, shared code, constitution) belongs to no Product.
- **Rule in CLAUDE.md only**: rejected; agent compliance would rest on trust rather than a check.
