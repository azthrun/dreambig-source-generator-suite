# Git hooks

Committed hooks that keep secrets out of the repo (ADR 0008) and enforce the commit conventions in `CLAUDE.md` (ADR 0007). Git does not run them until you enable them.

## Enable (once per clone)

From the repo root:

```bash
git config core.hooksPath .githooks
```

This covers every worktree of the clone. Check with `git config core.hooksPath` (prints `.githooks`).

## `pre-commit`

Runs [gitleaks](https://github.com/gitleaks/gitleaks) on the staged changes and rejects the commit when they contain a secret in a format gitleaks knows (API keys, tokens, private keys, ...). Findings are printed with the secret redacted: rule, file, line, and a fingerprint.

- **Needs gitleaks on `PATH`** (macOS: `brew install gitleaks`). Without it the hook rejects every commit and says how to install it, so a clone with hooks enabled can't skip the scan silently.
  GUI git clients (IDEs, SourceTree) may run hooks without Homebrew's bin dir on `PATH` and then report "gitleaks is not installed" even when it is; commit from a terminal or add that dir to the client's `PATH`.
- **A finding**: remove the secret from the change and read it from an environment variable, CI secret, or vault instead. If it was ever pushed, rotate it: removing it from the repo does not un-leak it.
- **A false positive**: add a `gitleaks:allow` comment on that line, or add the finding's fingerprint to a `.gitleaksignore` file at the repo root, and say why in the commit body.

CI runs the same scan over every commit a PR or push adds (`.github/workflows/ci.yml`, Secret scan), so a commit made with `--no-verify` or outside a clone with hooks is still caught before merge. Never use `--no-verify` to get past this hook: it is only for the `commit-msg` cases below, and only after the manual scan they describe. GitHub's secret scanning and push protection are a third layer, on the server.

## `commit-msg`

Runs `tools/check-commit-msg.cs` on the message and the staged files, and rejects the commit with the reasons when:

- the header is not `<type>(<scope>): <summary>` with a Conventional Commits type and a scope that is `repo` or a known **Product short code** (read from `<ProductShortCode>` in each Product's csproj);
- the message has an `Agent-Log:` trailer but no body, or the named Agent log is not added or changed in the commit.

Merge commits are exempt (the hook skips a commit that concludes a merge; `--commit` mode skips a commit with more than one parent).

Git strips every line starting with the comment character from a message written in the editor, but keeps them for `-m`/`-F`. The hook can't tell the two apart, so it treats the message as editor-written when it has a line from git's template (just the comment character, or the comment character plus a space or tab) and then drops every line starting with the comment character; otherwise it drops none, so `#6 fixed here` from `-m` is kept. Known misses: the hook may misjudge a message from an editor template without comment lines (`git commit --no-status`, `commit.status=false`) or a `-m` message with a line like `# Heading`, and ignores an explicit `--cleanup`/`commit.cleanup`. The result can be a false pass or a false reject. `--commit` mode (CI) checks the stored message and catches false passes; get past a false reject with `git commit --no-verify`, then check with `dotnet run --file tools/check-commit-msg.cs -- --commit HEAD`. `--no-verify` also skips the `pre-commit` secret scan, so run `gitleaks git --pre-commit --staged --redact` first and commit only if it finds nothing; CI scans the commit again. Everything below git's scissors line (`git commit -v`) is ignored. The comment character is `core.commentChar` when that is a single character, else `#`: `core.commentChar=auto`, a multi-character value and `core.commentString` aren't honoured.

The first run builds the checker (a few seconds); later runs reuse the build. The hook builds `tools/RepoTooling` and the shared build files (`Directory.*.props`/`.targets`, `global.json`, ...) from the working tree, so a broken uncommitted edit there makes the hook fail with a build error. Fix the edit, or run `gitleaks git --pre-commit --staged --redact` (`--no-verify` skips the secret scan too), commit with `--no-verify` only if it finds nothing, and check the commit afterwards with `--commit HEAD`; CI scans the commit again.

Check an existing commit, e.g. in CI:

```bash
dotnet run --file tools/check-commit-msg.cs -- --commit <rev>
```

On `git commit --amend` the hook compares the index with the commit being amended, not with its parent:

- An amend that changes no files (a reword, incl. a `reword` in `git rebase -i`) is checked against the files of the commit being amended, so an agent commit whose Agent log was in it passes.
- An amend that does change files is checked against those changes only, so an agent commit's amend is rejected unless it changes the Agent log again (e.g. records the amend in it).

An `--allow-empty` commit stages no change either, so it is checked against HEAD's files, just like a reword: an agent commit made with `--allow-empty` right after an agent commit can pass the hook although it changes no Agent log. `--commit` mode (CI) checks the commit's own files and catches it.
