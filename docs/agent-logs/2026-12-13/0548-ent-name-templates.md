# Name templates for DreamBig.Entities

## Goal

Implement #16: let a Consumer rename the Identity, Timestamps and Actor members with Name templates (`IdName = "{Entity}Id"`), on one Entity or on the Entity defaults, with the interfaces still reaching the renamed members.

## Done

- Five settings on both attributes: `IdName`, `CreatedAtName`, `UpdatedAtName`, `CreatedByName`, `UpdatedByName`.
- A renamed member gets an explicit interface implementation that forwards to it. An Entity without renamed members generates the same code as before (snapshot untouched).
- DBENT006, with a help page: a template that does not give a valid identifier, reported on the whole argument, for an Entity or for the Entity defaults.
- Tests through the existing harness, written test-first; README section and XML docs.
- F1 (review fixes): which diagnostic an invalid setting gets is now decided only in `InvalidSetting.ToProblem`, which throws for a setting it does not know instead of reporting DBENT006; corrected the `MemberSpec` summary.

## Decisions

- One check covers both a malformed template and a result that is not an identifier: after `{Entity}` is replaced, any other placeholder or stray brace is still there, and no identifier has a brace. There is no escape for a brace, since none could ever be valid.
- Whether a template is valid does not depend on the Entity, because the Entity's name is itself an identifier. So a wrong template on the Entity defaults is reported once, there, like `TimestampType` (DBENT005), and Entities that set that template themselves still generate.
- A template is checked even when its Member group is off, as for DBENT005.
- A keyword is a valid result and is escaped in the generated code. A template that starts with `@` is an error: the `@` is not part of the name, and the generated code adds it where needed.
- Forwarders use `this.`, because a member may be called `value` or `field`, which mean something else inside an accessor.
- No new snapshot: the one for a customised Entity belongs to #19.

## Open follow-ups

- Names that are valid but cannot be used together give compiler errors inside the generated part: two members with the same name, or a member named like its Entity (`IdName = "{Entity}"`). The spec has no diagnostic for it, and #20 covers only the Consumer's own members; filed as #28.
