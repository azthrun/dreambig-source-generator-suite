# One-time maintainer setup

Steps only a human with the right accounts can do (issue #9). Do them in this order: the Trusted Publishing policy must exist before the first release tag is pushed (`docs/releasing.md`). Step 2 is optional.

Values used below:

| What | Value |
| --- | --- |
| GitHub repository | `azthrun/dreambig-source-generator-suite` |
| Release workflow file | `release.yml` (`.github/workflows/release.yml`) |
| GitHub Actions environment | none |
| Package ID prefix | `DreamBig.*` |

## 1. Enable the committed hooks (every clone)

Once in every new clone; worktrees of that clone share the setting. The hooks block commits that contain a secret (`pre-commit`, gitleaks) or break the commit conventions (`commit-msg`).

1. Open a terminal at the root of the clone.
2. Install the .NET 10 SDK, feature band 10.0.100 or higher (any 10.0.x with x ≥ 100). The `commit-msg` hook runs `dotnet run --file tools/check-commit-msg.cs`, and `global.json` pins 10.0.100 with `rollForward: latestFeature`, which never moves to another major: an SDK 11 alone does not work. Check at the root of the clone (outside it, `dotnet --version` ignores `global.json`):

   ```bash
   dotnet --version
   ```

   It must print `10.0.x` with x ≥ 100 (e.g. `10.0.100`). An error instead means no matching SDK is installed.
3. Install [gitleaks](https://github.com/gitleaks/gitleaks#installing) for the `pre-commit` secret scan (macOS: `brew install gitleaks`); without it the hook rejects every commit. Check:

   ```bash
   gitleaks version
   ```

   It must print a version number (e.g. `8.30.1`). `command not found` instead means gitleaks is not installed or not on `PATH`.
4. Check the current setting:

   ```bash
   git config core.hooksPath
   ```

5. If it prints nothing, run:

   ```bash
   git config core.hooksPath .githooks
   ```

6. Check again: it prints `.githooks` (an absolute path to this clone's `.githooks` also works).
7. Optional smoke test: run `git commit --allow-empty -m "bad header"`.
   - Pass: the commit is rejected with `Commit message rejected (see CLAUDE.md, Commits):` followed by `Header 'bad header' must be '<type>(<scope>): <summary>' (Conventional Commits).` Nothing is committed.
   - A `dotnet` or SDK error instead (the commit also fails, but the checker never ran): go back to sub-step 2.
   - Rejected with `pre-commit: gitleaks is not installed` instead (the message checker never ran): go back to sub-step 3.
   - Accepted: the hooks aren't running. Undo with `git reset --soft HEAD~1`, then recheck sub-steps 4-6.

Details on both hooks: [`.githooks/README.md`](../.githooks/README.md).

## 2. Reserve the `DreamBig.` package ID prefix on nuget.org (optional)

A reserved prefix stops other accounts from publishing `DreamBig.*` packages and shows the verified checkmark on nuget.org. Releases work without it. Skipping it means another account can take a `DreamBig.<Product>` ID before that Product's first release, which then fails, and look-alike packages carry no visible difference from yours. To lower that risk, publish each Product early (a prerelease is enough) to claim its ID. A prefix can still be requested later; nuget.org can apply it to IDs the account already owns. Reservation is by email and nuget.org gives no turnaround time, so if you do want it, do it first.

1. Sign in at <https://www.nuget.org> with the account that will own the packages.
2. Note the account's display name: click your username (top right) → **Account settings**; it is the username shown there.
3. Send an email from the account's registered email address to `account@nuget.org`:
   - Subject: `ID prefix reservation request: DreamBig.*`
   - Body: the owner display name from step 2; the prefix `DreamBig.*`; that it is for the DreamBig Source Generator Suite, `https://github.com/azthrun/dreambig-source-generator-suite`, whose every package is named `DreamBig.<Product>`; and that the prefix should be reserved, not public (other owners must not publish under it).
4. Answer any identity questions nuget.org sends back.
5. When accepted, check: open any `DreamBig.` package page later (or search `DreamBig.` on nuget.org) and look for the reserved-prefix checkmark next to the package ID.

Send back: the acceptance (or rejection reason) email's date.

## 3. Create the Trusted Publishing policy on nuget.org

The release workflow logs in with GitHub OIDC (ADR 0005); this policy is what nuget.org matches it against. No API key is created.

1. Sign in at <https://www.nuget.org> with the account that will own the packages (the prefix owner, if you did step 2).
2. Click your username (top right) → **Trusted Publishing**.
3. Add a new trusted publishing policy and fill in:
   - Owner of the policy: your own account, not an organization. If the form asks for a policy name, any name works, e.g. `dreambig-source-generator-suite release`.
   - **Repository Owner**: `azthrun`
   - **Repository**: `dreambig-source-generator-suite`
   - **Workflow File**: `release.yml` (the file name only, without `.github/workflows/`).
   - **Environment**: leave empty (the workflow uses no GitHub Actions environment).
4. Set the policy's scopes (the nuget.org docs give no exact labels for these settings):
   - Allowed actions: pushing new packages **and** pushing new versions of existing packages. Every Product's first release pushes a brand-new package ID, so a policy limited to new versions of existing packages would reject it.
   - Package glob pattern: `DreamBig.*`, so the policy covers every Product and nothing else the account owns.
5. Save. The policy may show as temporarily active for 7 days; it becomes permanently active after its first successful publish. If 7 days pass without a release it turns inactive; restart the window from the same page before the first release.

Send back: a screenshot or the text of the policy row (fields, scopes with their glob pattern, and status).

## 4. Set the `NUGET_USER` repository variable on GitHub

`NuGet/login` in the release workflow needs the nuget.org username that owns the policy. It is a name, not a secret, so it is a variable.

1. Open <https://github.com/azthrun/dreambig-source-generator-suite>.
2. **Settings** → **Secrets and variables** (left sidebar, under **Security**) → **Actions** → **Variables** tab → **New repository variable**.
3. **Name**: `NUGET_USER`. **Value**: the nuget.org username of the account that owns the policy in step 3: click your username (top right) → **Account settings** (not the email address).
4. **Add variable**.

Or from a terminal signed in to `gh` as a repo admin:

```bash
gh variable set NUGET_USER --repo azthrun/dreambig-source-generator-suite --body <nuget-username>
```

Send back: the output of `gh variable list --repo azthrun/dreambig-source-generator-suite`.

## 5. Apply the rulesets

Two rulesets, stored in [`.github/rulesets/`](../.github/rulesets/), block history rewrites without requiring pull requests or status checks:

- `main.json` (**Protect main**): no deletion of `main`, no force-push to it.
- `release-tags.json` (**Protect release tags**): `DreamBig.*/v*` tags can be created but never deleted, moved, or force-pushed (release tags are permanent, `docs/releasing.md`).

Neither has bypass actors; a repo admin can still edit or disable a ruleset under **Settings** → **Rules** → **Rulesets**.

An agent applies them with `gh` only after you approve in chat. To apply them yourself, from the repo root, signed in to `gh` as a repo admin:

```bash
gh api --method POST repos/azthrun/dreambig-source-generator-suite/rulesets --input .github/rulesets/main.json
```

```bash
gh api --method POST repos/azthrun/dreambig-source-generator-suite/rulesets --input .github/rulesets/release-tags.json
```

Check: **Settings** → **Rules** → **Rulesets** lists both as **Active**, or:

```bash
gh api repos/azthrun/dreambig-source-generator-suite/rulesets --jq '.[] | [.id, .name, .target, .enforcement] | @tsv'
```

To change one later, edit its JSON file and update the existing ruleset (`<id>` from the command above) rather than creating a second:

```bash
gh api --method PUT repos/azthrun/dreambig-source-generator-suite/rulesets/<id> --input .github/rulesets/main.json
```

## 6. Dependabot

Nothing to enable: [`.github/dependabot.yml`](../.github/dependabot.yml) turns on weekly version updates once it is on `main`. Check under **Insights** → **Dependency graph** → **Dependabot** that both ecosystems (NuGet and GitHub Actions) show a recent check. It opens one grouped PR per ecosystem and never proposes `Microsoft.CodeAnalysis.*` (Roslyn floor, ADR 0003) or `Verify.XunitV3` 33+ (licence; see `Directory.Packages.props`).
