# DreamBig Source Generator Suite

Home of every C# source-generator offering published to nuget.org, sharing one constitution, build, and release pipeline.

## Language

**Product**:
One source-generator offering that ships to consumers as exactly one NuGet package.
_Avoid_: project (reserved for a `.csproj` file), library, package (when meaning the offering rather than the `.nupkg`)

**Consumer**:
A developer or codebase that installs a **Product** and receives its generated code.
_Avoid_: user, client

**Product short code**:
A permanent, unique 2–6 uppercase-letter identifier for a **Product** (e.g. `FOO`), distinct from its package name.
_Avoid_: prefix, abbreviation

## Product history

**Release notes**:
The Consumer-facing summary of what one published version of a **Product** contains, one file per version.
_Avoid_: changelog, what's new

**Prerelease**:
A published version of a **Product** with a SemVer prerelease label (`1.0.0-alpha.1`, `-beta.N`, `-rc.N`) that comes before the stable version of the same number. NuGet hides it unless the Consumer opts in.
_Avoid_: preview, nightly, pre-release

## Agent work

**Agent log**:
The record of one coding-agent session's work in this repo: its goal, decisions, abandoned approaches, and open follow-ups that git history does not capture. Agent logs are grouped by calendar day.
_Avoid_: changelog, session log, journal
