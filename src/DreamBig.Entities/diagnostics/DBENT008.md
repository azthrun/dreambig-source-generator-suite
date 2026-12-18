# DBENT008: The Entity already has a member that DreamBig.Entities would generate

| Property | Value |
| --- | --- |
| Severity | Warning |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An Entity declares a member with the same name and type as one DreamBig.Entities would generate, or inherits one without a base class that is an Entity in between. The type does not matter when the Entity implements the interface's member explicitly itself. The warning is on the Entity's name, once per Entity, and lists every such member: "The Entity 'Order' already has 'Id', 'CreatedBy', which DreamBig.Entities therefore does not generate; remove your own declaration to get the generated member, or use a Name template to give the generated member another name".

## Rule description

Your member wins. It is not generated again, and the Member group's interface reaches your member, so code written against the interfaces works as for any other Entity:

```csharp
// Id is not generated; IHasId<Guid>.Id reads and sets this one.
[Entity]
public partial class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
}
```

- The names compared are the ones the Entity ends up with, after its Name templates and the Entity defaults.
- Your member can be a property or a field, and it does not have to be public: a `private set` limits your own code, while the interface can still set the value.
- A reference type counts as the same type with and without `?`. If you declare `public string CreatedBy { get; set; }`, the interface still has `string?`, so setting it to `null` through the interface also sets your member to `null`.
- If your member is `[Obsolete]`, using it through the interface gives no warning.
- If the Entity has its own explicit implementation of the interface's member, such as `Guid IHasId<Guid>.Id { get; set; }`, the interface uses that one. Your member `Id` is then kept whatever its type, and is listed here too.

A member that the Entity inherits from or through a base class that is itself an Entity, so also one declared on a plain class further up, takes the generated member's place in the same way, but without this warning.

Otherwise, a member of another type, or one that cannot be set, is an error instead ([DBENT009](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT009.md)).

## How to fix

Do one of these:

- Remove your declaration, and use the generated member.
- Keep both, by giving the generated member another name with its Name template, such as `[Entity(IdName = "{Entity}Id")]`.
- Switch the Member group off, such as `[Entity(UseId = false)]`. The Entity then does not implement its interface.

If your own member is what you want, turn the warning off in the project file. A `#pragma warning disable` has no effect on it:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);DBENT008</NoWarn>
</PropertyGroup>
```
