# DBENT002: An Entity must be a class or record class that is not static

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A struct, record struct or static class is marked with `[Entity]`. The error is on the type's name. For a static class declared in several parts, it is on the name in a part that has the `static` modifier, which need not be the part with `[Entity]`.

The message says which of the two it is:

- A struct or record struct: "'Order' is a struct, but [Entity] applies only to a class or record class; declare it as a class or record class, or remove [Entity]".
- A static class: "'Order' is a static class, but [Entity] applies only to a class or record class that can have instances; remove the static modifier, or remove [Entity]".

## Rule description

An Entity is a reference type that has instances: each one is tracked by identity, passed around and updated in place, and Stamping sets its values through interfaces.

- Those interfaces would act on a boxed copy of a struct. The compiler also reports CS0592 on the attribute, since `[Entity]` is not valid on a struct.
- A static class has no instances, so it can neither have the members an Entity gets nor implement their interfaces.

DreamBig.Entities therefore generates nothing for such a type; other Entities are not affected. An Entity may be nested in a struct or in a static class.

## How to fix

For a struct or record struct, declare the type as a `partial class` or `partial record class`. For a static class, remove `static` from every part of it.

```csharp
[Entity]
public partial record class Order(decimal Total);
```

If the type is not an Entity, remove `[Entity]`.
