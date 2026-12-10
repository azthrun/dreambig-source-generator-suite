# Commit-message checker and commit-msg hook

## Goal

Enforce the commit conventions locally (#6, ADR 0007): a tested checker core, a C# file-based app around it, a committed `commit-msg` hook, and documented `core.hooksPath` setup.

## Done

- `tools/RepoTooling/CommitMessage/CommitMessageChecker.cs`: pure core; input message + files in the commit + known short codes, output a list of reasons (empty = pass).
- `tools/check-commit-msg.cs`: thin shell. `<message-file>` mode (hook) takes files from `git diff --cached`; `--commit <rev>` mode checks an existing commit (for #7's CI step). Short codes come from `ExistingProducts.Discover`.
- `.githooks/commit-msg`: POSIX sh shim that `exec`s the checker; `.githooks/README.md` documents enabling and the rules; one-line pointer in `CLAUDE.md`; root `.gitattributes` keeps `.githooks/*` LF so the sh shim works from a Windows checkout.
- Tests: `CommitMessageCheckerTests` (rules) and `CommitMsgHookTests` (real hook in a temp repo: rejects bad header, unknown scope, unstaged log, deleted log; accepts a valid agent commit, `commit -a`, a reword amend, a `#6 ...` body line, a real merge; `--commit` mode passes/fails, incl. a merge and a non-merge with a merge-like message).

## Decisions

- Types: the conventional set (`build chore ci docs feat fix perf refactor revert style test`); scope is required; `!` for breaking changes allowed.
- An `Agent-Log:` trailer must sit in the final trailer block (git trailer semantics, key case-insensitive); exactly one; path must match `docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md` with a lowercase kebab slug; the file must be added or modified (deletions don't count) in the commit.
- Trailer block = the last paragraph when every line is a `Key: value` trailer, a folded continuation, or `(cherry picked from commit ...`. "Body" = any paragraph before it; the header must be followed by a blank line. So a message whose only paragraph after the header is `Why: because` + `Agent-Log: x` has no body: git (`git interpret-trailers --parse`) also reads both lines as trailers, so this matches git rather than guessing intent.
- The hook gets the raw message (before git's cleanup), so the core strips comments and the verbose-mode scissors section and normalises blank lines like `git stripspace`. Git's default cleanup strips every comment-char line in editor mode but none for `-m`/`-F`, and the hook can't see which was used; heuristic: if the message has a template comment line (bare comment char, or comment char + space/tab, which the editor template usually adds) every line starting with the comment char is dropped, otherwise none is, so a `-m` line like `#6 fixed here` stays body. Known limitations (documented in `.githooks/README.md`): a comment-free editor template (`--no-status`, `commit.status=false`) or a `-m` line like `# Heading` may be misjudged either way (false pass, caught by `--commit` mode/CI, or false reject, bypassed with `--no-verify` then `--commit HEAD`); an explicit `--cleanup`/`commit.cleanup` is ignored. Abandoned (F1): dropping only template-style comment lines, which kept `#6 ...` lines that git strips in editor mode. The scissors line always cuts. The CLI uses `core.commentChar` when it is a single character, else `#` (unset, `auto`, multi-char); `core.commentString` isn't read (known miss). `--commit` mode passes no comment char since stored messages are already clean.
- Merges: the CLI, not the core, exempts them, by structure rather than header text: hook mode exits 0 when `MERGE_HEAD` exists (verified: `git merge` runs `commit-msg` with `MERGE_HEAD` set), `--commit` mode when the commit has more than one parent. Abandoned: matching `Merge branch ...` headers in the core, which also exempted hand-made non-merge commits with such a message.
- `fixup!`/`squash!` and git's default `Revert "..."` fail the header rule. `git revert --no-edit` does not run `commit-msg`, so a default revert message is caught by `--commit` mode (CI), not the hook.
- Files use `-z` output so non-ASCII paths aren't quoted. In the hook `GIT_INDEX_FILE` points at the index being committed, so `commit -a`/`commit <paths>` work.
- Amend/reword: if the index has no change at all against HEAD (checked with an unfiltered `git diff --cached --quiet`, so a deletion-only commit isn't mistaken for one), the commit is a reword (`--amend` with nothing staged, `rebase -i` reword) or `--allow-empty`, and the hook checks HEAD's own files instead (skipped when HEAD is unborn). Known limitation: an `--allow-empty` agent commit after an agent commit is indistinguishable from a reword, so it can pass the hook falsely; `--commit` mode (CI) catches it (documented in `.githooks/README.md`). Amends that stage changes are still checked against those changes only, so an agent commit's amend must change the log again; documented rather than detecting amend via the parent process. A first attempt keyed the reword case on the `--diff-filter=d` file list being empty, which let a commit that only deletes the Agent log through; the hook test caught it.
- The hook builds `tools/RepoTooling` and the shared build files from the working tree; a broken uncommitted edit there fails the hook with a build error (documented: fix, or `--no-verify` then `--commit HEAD`).
- `CommitMsgHookTests` copies the checker into its own temp repo, so its `dotnet run --file` builds don't share caches with `NewProductToolGroup`; it stays outside that collection. The `--commit` check runs from the temp repo's own copy. No shared test files were edited (eases merging with #4/#5).
- `--commit <rev>` verifies the revision first (`git rev-parse -q --verify <rev>^{commit}`) and exits 2 with `Unknown revision '<rev>'.` instead of throwing.
- The hook is not enabled in this clone by the agent (shared `.git/config`); it was exercised in tests and via `git -c core.hooksPath=.githooks`.

## Review

R1 found 9 issues, fixed in F1: CRLF risk for the sh hook (`.gitattributes`); rewords rejected (HEAD's files on an empty staged diff); `#6 ...` body lines dropped as comments and `core.commentChar` ignored; cherry-pick line broke trailer-block detection; header-text merge exemption replaced by MERGE_HEAD/parent-count checks in the CLI; wrong claim that the hook rejects `git revert --no-edit` messages; undocumented build-error failure mode; `CLAUDE.md` line overstated what the hook checks; hook tests didn't cover `commit -a`, log deletion, merges, rewords, or `#` body lines.

R2 found 5 low issues; F2 fixed 1-4, 5 (amend that stages a forgotten file is rejected) stays a documented limitation. Fixed: editor-mode `#...` lines kept as body (comment heuristic above); `--allow-empty` false pass undocumented; `--commit` with an unknown revision threw; no tests for a non-`#` comment char or folded trailer continuations.

R3 found 2 low issues (comment heuristic premise, `# Heading` in -m); F3 documented them as limitations rather than reading `commit.status`/`commit.cleanup`, since CLI flags can't be seen from the hook anyway.

R4 found 3 low doc inaccuracies (misjudgement direction, commentChar auto/multi-char); F4 corrected the wording.

R5 (F4's wording only): no issues; loop ended clean.

## Follow-ups

- #7: CI can run `dotnet run --file tools/check-commit-msg.cs -- --commit <sha>` per PR commit.
- #10: final `CLAUDE.md` should keep pointing at `.githooks/README.md` for hook setup.
