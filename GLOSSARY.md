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

## DreamBig.Entities

**Entity**:
A **Consumer** type marked to receive the members that `DreamBig.Entities` generates.
_Avoid_: model, table, domain object

**Base Entity**:
An **Entity** that another **Entity** derives from, directly or through other classes. It decides the types and names of the **Member groups** it has for every **Entity** below it.
_Avoid_: parent, root (unless it is the topmost one)

**Member group**:
A set of related generated members on an **Entity** that is switched on or off as a unit and exposed through one interface: Identity, Timestamps, Actor, Soft delete, or Concurrency token. Soft delete has a second interface, for the member it adds only when Actor is on.
_Avoid_: feature, mixin, trait

**Id equality**:
The opt-in equality under which two instances of an **Entity** are equal when they have the same Id. It is not a **Member group**: the topmost **Entity** of a hierarchy decides it for every **Entity** below.
_Avoid_: value equality (what records have), identity equality

**Entity defaults**:
The assembly-wide settings that apply to every **Entity** in that assembly unless the **Entity** overrides them.
_Avoid_: global config, conventions

**Name template**:
The pattern that names a generated member, optionally built from the **Entity**'s own name.
_Avoid_: naming convention, format string

**Stamping**:
Setting an **Entity**'s timestamp, actor, or soft-delete values when it is saved; always done by the **Consumer**'s code, never by the **Product**.
_Avoid_: auditing, populating
