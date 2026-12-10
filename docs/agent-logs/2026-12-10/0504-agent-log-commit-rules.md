# Agent-log and commit rules in CLAUDE.md

## Goal

Make the Agent log and commit rules from ADR 0007 live for every agent session from now on (#2).

## Done

- Added Agent log and Commits sections to `CLAUDE.md`, ahead of the existing Agent skills block; the Domain docs line now tells agents to use the glossary and ADRs.
- Created the agent-logs folder with this log as its first entry.

## Decisions

- Commit rules shown as one message template plus three bullets; the template carries the trailer names and order, so the bullets only state when each part applies.
- Scope rule: Product short code for work inside one Product, `repo` for everything else (CI, shared code, constitution), matching ADR 0007's reason for rejecting per-Product logs.
- Log path uses the session-start time, so the name is fixed before any commit references it.
- Multi-commit sessions: one log per session, added in the first commit and updated in later ones, so every `Agent-Log:` trailer names a log covering its commit without spawning a log per commit.
- Enforcement (commit-msg hook, CI check) left out of `CLAUDE.md`; it lands with #6 and #7.

## Follow-ups

- #6: commit-msg checker and hook.
- #7: CI check of PR commits.
- #10: final `CLAUDE.md` refines this lean version.
