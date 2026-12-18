# DreamBig.Entities declares members and never stamps them

`DreamBig.Entities` generates properties and implements one generic interface per **Member group** (`IHasId<TId>`, `ITimestamped<TTimestamp>`, …). Soft delete has two, `ISoftDeletable<TTimestamp>` and `IDeletionActorStamped<TActor>`, because `DeletedBy` exists only when Actor is on. The **Product** does not set the values of these properties, ship ORM integration, or put mapping attributes on them. **Stamping** is the **Consumer**'s job, written once against those interfaces. This keeps the **Product** usable unchanged with EF Core, NHibernate, Dapper, or any other data access, and keeps the package at the attributes library plus generator that ADR 0002 allows. The interfaces are the seam: a renamed or init-only member still satisfies its interface through an explicit implementation, so one Stamping hook works for every **Entity**.

## Considered Options

- **Ship an EF Core `SaveChanges` interceptor that stamps timestamps and actors**: rejected. It ties the Product to one ORM and adds a runtime dependency. If wanted, it belongs in a separate Product.
- **Emit `[Key]`, `[Timestamp]`, `[ConcurrencyCheck]`**: rejected. Only some ORMs honour them, and they pull in `System.ComponentModel.DataAnnotations`. Mapping stays in the Consumer's ORM configuration, and the README shows snippets.
- **Initialisers such as `= Guid.NewGuid()` or `= DateTimeOffset.UtcNow`**: rejected. Key generation and the clock source belong to the Consumer or the database.
