# Entity hierarchies for DreamBig.Entities

## Goal

Implement #21: an Entity that derives from another Entity, also one in a referenced assembly, gets only the Member groups its base lacks.

## Done

- The transform records every base Entity as data (`BaseEntity`); `InheritedGroups` adds up what they have, and `EntityPart.Resolve` leaves those groups out.
- DBENT010 (error, conflicting type or name) and DBENT011 (warning, opt-out without effect), each on the attribute argument and with a help page.
- Tests through the existing harness, which can now build a library from source; snapshot 5; README section.

## Decisions

- What a base Entity has is worked out from its `[Entity]` and the Entity defaults of its own assembly, not from its members. Generated members of the same project are invisible to the generator, so reading members would need a second way for referenced assemblies.
- Only settings on the derived `[Entity]` itself are reported. Entity defaults that differ (the base Entity is in another assembly) just do not reach the inherited groups: the Consumer could not fix that except by repeating the base's settings on every Entity.
- A Member group the base switches off is generated on the derived Entity unless it opts out too, as the issue says ("only the Member groups its base lacks").
- `{Entity}` is filled in before names are compared, so the same template on both Entities is a conflict when written on the derived one. The Entity wants `DogId` and has `AnimalId`.
- A derived Entity that adds Soft delete or Timestamps uses the base's timestamp and actor types, so one hierarchy has one of each.
- After DBENT010 the groups the base lacks are still generated, so code using them gets no errors of its own.
- The search for existing members (#20) no longer stops at a base Entity: a member there with the name of one of a lacking group would be hidden (CS0108). It stands in without DBENT008, and is DBENT009 if it cannot. Members generated for a base in the same project are added from its settings.
- A base setting that is itself invalid is not also reported as a conflict.
- Nullable annotations inside a type (`List<string?>`) are ignored when types are compared, since attributes in a referenced assembly do not have them.

## Open follow-ups

- Id equality only on the root Entity of a hierarchy belongs to the Id equality ticket.
