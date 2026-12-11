# DBENT001: Class marked with [Example] must be partial and top-level

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A class (or record class) marked with `[Example]` is not declared `partial`, or is nested inside another type.

## Rule description

DreamBig.Entities adds members to every class marked with `[Example]` by generating another part of that class. That is only possible when the class is declared `partial` and is not nested in another type.

## How to fix

Declare the class `partial` and move it out of its containing type.

```csharp
[Example]
public partial class Target;
```
