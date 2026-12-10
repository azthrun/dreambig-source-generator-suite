# Constitution docs

## Goal

Finish the constitution (#10): `CODING_STANDARDS.md` with the judgement rules `/code-review` enforces, `CLAUDE.md` as lean pointers plus the Agent log and commit rules, and a root README introducing the suite with an empty Product table.

## Done

- `CODING_STANDARDS.md`: generator design, generated code, diagnostics, tests (minimal Verify), docs and Release notes, shared source.
- `CLAUDE.md`: a "Where things are" pointer list (standards, glossary, ADRs, `new-product`, releasing); the three "Agent skills" subsections condensed to one line each; Agent log and Commits sections kept; hook setup folded into Commits.
- `README.md`: suite intro, empty Product table, row template, contributor commands, links.
- R1 review fixes: hook scope stated precisely in `CLAUDE.md`; test, scaffold-claim, nested/generic, cancellation, and `CompatibilitySuppressions.xml` rules narrowed in `CODING_STANDARDS.md`; `## Agent skills` restored in `CLAUDE.md`; `src/Shared/README.md` reduced to a pointer; first-release README row added as step 7 of `docs/releasing.md` and worded the same in all three places.
- R2 review fixes: cancellation rule scoped to helpers making cancellable Roslyn calls; `IsExternalInit`-style polyfills exempted from the second-Product rule for `src/Shared/`; help-link bullet no longer implies changing a shipped rule's meaning; `build/Attributes.targets` package-validation comment aligned with "Breaking changes".

## Decisions

- Left out of `CODING_STANDARDS.md` because tooling enforces it: style and naming (`.editorconfig`, `EnforceCodeStyleInBuild`, CI format check), strictness and warnings-as-errors, `netstandard2.0` and the Roslyn floor (build props, CPM), banned analyzer APIs and `ISourceGenerator` (RS1035, RS1042 via `EnforceExtendedAnalyzerRules`), diagnostic title/message format (RS1031-RS1033), diagnostic release tracking (RS2000-RS2008), attributes XML-doc presence (CS1591), package README presence (NU5039), attributes API breaks (package validation), commit format (hook + CI), Release-notes presence (release gate). The standards say only the judgement half of each (e.g. XML docs must be useful; generated-code breaks count as major).
- Generated-code rules are written against the scaffold's example generator, which already follows them, so the scaffold doubles as the reference implementation.
- README badge uses `nuget/v` (stable); row added at first release, since the badge does not resolve before the package exists.
- `CLAUDE.md` keeps an `## Agent skills` heading for the issue tracker, triage labels, and domain docs: skills look for that heading, so folding it into "Where things are" broke them.
- `src/Shared/README.md` points at `CODING_STANDARDS.md` instead of restating the rule, after its copy drifted ("when a Product needs it" vs "a second Product").
- `CLAUDE.md` hook check says "prints nothing" rather than "prints `.githooks`": `core.hooksPath` may be absolute (it is in the maintainer's clone).
- `build/Attributes.targets` comment changed (comment only) because it allowed suppressing an intentional break within a major, contradicting `CODING_STANDARDS.md`; one source of truth for when suppression is allowed.

## Follow-ups

- None.
