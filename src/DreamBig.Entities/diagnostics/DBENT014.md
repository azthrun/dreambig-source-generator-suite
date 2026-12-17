# DBENT014: The Entity already has something that is in the way of Id equality

| Property | Value |
| --- | --- |
| Severity | Warning |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`UseIdEquality` is `true` for an Entity that already has something that Id equality would collide with or replace: an equality member of its own or from a base class, or a type parameter, another member or a name of its own that is the name of a generated equality member, such as `Equals`. The warning is on that argument, or on the Entity's name when the setting comes from the Entity defaults, and lists what is there: "The Entity 'Order' already has 'Equals', 'GetHashCode', so DreamBig.Entities generates no Id equality for it; remove or rename your own to get the generated one, or set UseIdEquality to false".

```csharp
[Entity(UseIdEquality = true)] // DBENT014
public partial class Order
{
    public override bool Equals(object? obj) => obj is Order other && other.Id == Id;

    public override int GetHashCode() => Id.GetHashCode();
}
```

## Rule description

Your code wins, and no part of Id equality is generated: a mix of your members and generated ones could give two answers to the same question. The Entity's other members are still generated.

These count, on an Entity `Order`:

- `Equals(object)` and `GetHashCode()`, declared on the Entity or inherited from a base class. An `abstract override` in a base class has no code to keep, so it does not count, and the generated one implements it.
- `Equals(Order)`, also as an explicit implementation of `IEquatable<Order>`, declared on the Entity or inherited, for example from a generic base class `Base<Order>` that declares `Equals(T)`. An inherited one counts also when it is `abstract`.
- The operators `==` and `!=` between two `Order`s.
- A plain method with the signature of a generated operator, `op_Equality(Order, Order)` or `op_Inequality(Order, Order)`, listed as `==` or `!=`. An inherited one counts only when it is `virtual`, `abstract` or an `override`, and no nearer base class hides it with a member that the Entity can access.
- Any member named `Equals` or `GetHashCode` that is not a method, such as a property, declared on the Entity or inherited from a base class and accessible in the Entity.
- Anything else of the Entity with the name of a generated method or operator (`Equals`, `GetHashCode`, `op_Equality` or `op_Inequality`), which leaves no room for that one: a type parameter, as in `Order<Equals>`, the Entity's own name, or a property, field, event or nested type named `op_Equality` or `op_Inequality`. An inherited one with the name of an operator counts only when it is an `abstract` property or event.

An overload with other parameters, such as `Equals(string)`, does not count.

## How to fix

Do one of these:

- Remove your own equality, and use the generated one. Rename a type parameter, member or Entity that only has the name of a generated method or operator.
- Keep yours, and set `UseIdEquality = false` on the Entity, or remove the setting if it is written there.
