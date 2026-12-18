# DBENT015: A generated member cannot have the type from a setting

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`IdType`, `ActorType` or `ConcurrencyTokenType`, on an `[Entity]` or on the `[assembly: EntityDefaults]`, is a type that the generated members cannot have. The message names the setting, the type and the reason.

```csharp
[Entity(IdType = typeof(List<>))] // DBENT015: no type arguments
public partial class Order;

internal class CustomerKey;

[Entity(IdType = typeof(CustomerKey))] // DBENT015: CustomerKey is internal, Customer is public
public partial class Customer;
```

## Rule description

The generated members are public properties in a file of their own, and an interface such as `IHasId<TId>` has their type as its type argument. Two kinds of type do not work there.

**Types that no Entity can have.** The error is on the argument, also when the setting has no effect, such as `IdType` with `UseId = false`:

- `void`;
- a generic type without its type arguments, such as `List<>`;
- a static class;
- a `ref struct`, such as `Span<int>`, and `TypedReference`;
- a pointer or function pointer, or a type built from one, such as `int*[]`;
- `dynamic`, or a type built from it, such as `List<dynamic>`.

Until this is fixed, nothing is generated for the Entity with the error. When the error is on the Entity defaults, nothing is generated for any Entity that does not set the same setting itself.

**Types that this Entity cannot have:**

- A type that is less accessible than the Entity, such as an `internal` type on a `public` Entity. The types that contain the Entity count too: a `public` Entity in an `internal` class can have an `internal` type.
- A type with the `file` modifier, whatever the accessibility of the Entity.

This includes types built from one, such as `List<CustomerKey>` and `CustomerKey[]`. The error is on the argument if the Entity sets the type itself. If the type comes from the Entity defaults or a base Entity, the error is on the name of each Entity that cannot have it. Until this is fixed, nothing is generated for that Entity; others are not affected. It is no error when the Entity gets no generated member of the type: its Member group is off or inherited, or the Entity already has all the members.

A type that does not exist is reported by the compiler, not by this rule.

## How to fix

- For a type without its type arguments, add them: `typeof(List<string>)`.
- For `dynamic`, use `object`, and for a pointer, use `nint`.
- For a less accessible type, make it at least as accessible as the Entity, or make the Entity less accessible.
- For a `file` type, remove the modifier and make the type at least as accessible as the Entity.
- When the type comes from a base Entity, which the message then names, change it on the `[Entity]` of that base Entity, or on the Entity defaults if it gets the type from there. Setting another type on the derived Entity gives [DBENT010](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT010.md).
- Otherwise, you can also use another type. When the type comes from the Entity defaults, the Entity can set its own:

```csharp
[assembly: EntityDefaults(ActorType = typeof(StaffKey))]

internal class StaffKey;

[Entity] // Can have StaffKey: it is internal too.
internal partial class AuditEntry;

[Entity(ActorType = typeof(Guid))]
public partial class Order;
```
