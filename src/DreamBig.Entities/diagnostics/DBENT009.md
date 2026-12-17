# DBENT009: A member of the Entity cannot take the place of the generated one

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

An Entity declares a member with the name of one DreamBig.Entities would generate, or inherits one from a base class, and that member cannot take its place. It does not have to when the Entity implements the interface's member explicitly itself. The error is on the name of your member, or on the Entity's name when the member comes from another assembly or is one generated for a base Entity.

The message says why:

- It has another type: "The Entity 'Order' already has a member 'Id' of type 'int', but the generated member of that name has type 'System.Guid'; change the type of either one so they match, or use a Name template to give the generated member another name".
- Its type is the right one, but DreamBig.Entities cannot see that, because the type needs a `global using` that another source generator emits: "The Entity 'Order' already has a member 'Id' with the generated member's type 'System.Guid', but DreamBig.Entities cannot see that because the type needs a global using that another source generator emits; use the type's full name or write the using in your project (an alias under another name)".
- The Entity cannot both read and set it: "The Entity 'Order' already has a member 'Id', but it cannot take the place of the generated member of that name because the Entity cannot both read and set it; make it a property with get and set accessors, or use a Name template to give the generated member another name".

## Rule description

Your member is kept, and a type cannot have two members with one name, so the interface of the Member group has to reach yours. That needs the same type, and a property or field that can be read and set from inside the Entity. These cannot be:

| Member | Why |
| --- | --- |
| `public Guid Id { get; }`, `public Guid Id { get; init; }`, `public readonly Guid Id;` | It cannot be set after the Entity is created. |
| `partial record Order(Guid Id)` | The property of a record parameter is init-only. |
| `public Guid Id { get; private set; }` in a base class | The Entity cannot use the `private` accessor. |
| `public static Guid Id { get; set; }` | It does not belong to one Entity. |
| A method, event or nested type | It holds no value. |

The names compared are the ones the Entity ends up with, after its Name templates and the Entity defaults. The members of a Member group that a base Entity already has do not count, because they are not generated again. A `private` member of a base class does not count either, because the Entity cannot see it. A member is also no error when the Entity implements the interface's member explicitly itself, such as `Guid IHasId<Guid>.Id { get; set; }`: the interface then does not need yours ([DBENT008](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT008.md)).

An inherited member can come from a library and have a type from another assembly that your project does not reference. Unless the generated member has that same type, this is the same error, and the message names the missing type; adding the reference alone does not fix it. A missing type that your own project writes, on a member or in the base class the member is inherited through (`class Order : LibraryBase<Missing>`), is left to the compiler's error. So is a missing type on the inherited member when the setting that decides the generated member's type, on `[Entity]` or on the Entity defaults, names the same missing type. A setting that names another type your project does not have, such as one that another generator emits, does not match the member, so that is this error.

A type that another source generator emits is not missing to the compiler, but DreamBig.Entities cannot see it, because source generators cannot see each other's output. A member with such a type, such as `public CustomerKey Id { get; set; }`, is this error too. An analyzer in the package reports it, so you do not get it if you turn analyzers off. The types match only when DreamBig.Entities can see the type: declare it in your project or in an assembly it references, and set it, such as with `IdType`. Setting a type that it cannot see is [DBENT017](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT017.md) instead.

The same goes for a `global using` that another source generator emits, such as `global using Key = System.Guid;`. A member `public Key Id { get; set; }` then has the type of the generated `Id`, but DreamBig.Entities does not know what `Key` is. It is no error when the Entity already implements the whole interface with the members that the generated code would use, such as `class Order : IHasId<Key>` with that `Id`, or explicitly itself. It stays an error when the interface uses another member, such as the `Id` of a base class that yours hides or an `Id` beside the one that `IdName` names, and when the Entity should also get Id equality, which needs a type that DreamBig.Entities can see.

Until this is fixed, the Entity does not implement the interface of that Member group. The group's other members, and the other Member groups, are still generated.

## How to fix

Do one of these:

- Make the types match: change the type of your member, or the generated one with `IdType`, `TimestampType`, `ActorType` or `ConcurrencyTokenType`.
- If only a `global using` from another source generator is missing, use the type's full name, such as `System.Guid`, or write the using in your project too. An alias needs another name there: the same alias twice is the compiler's error CS1537.
- Give your member `get` and `set` accessors. The `set` accessor can be `private`, or `protected` in a base class.
- Keep both, by giving the generated member another name with its Name template.
- Implement the interface's member yourself, explicitly.
- Switch the Member group off, such as `[Entity(UseId = false)]`.

```csharp
// The generated Id would be a Guid; IdType makes it match the Entity's own.
[Entity(IdType = typeof(int))]
public partial class Order
{
    public int Id { get; set; }
}
```
