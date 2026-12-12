# DBENT003: DreamBig.Entities needs C# 8 or later

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A type is marked with `[Entity]` in a project whose C# language version is below 8, for example a .NET Framework project on its default C# 7.3. The error is on the Entity's name.

## Rule description

The members DreamBig.Entities generates use nullable reference types, such as `string? CreatedBy`, which need C# 8 or later. On an older language version the generated code would not compile, so DreamBig.Entities generates nothing for the Entity and reports this error instead.

## How to fix

Set the project's language version to 8.0 or later in its `.csproj`. C# 8 works on every target framework, .NET Framework included.

```xml
<PropertyGroup>
  <LangVersion>8.0</LangVersion>
</PropertyGroup>
```
