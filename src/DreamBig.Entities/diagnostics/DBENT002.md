# DBENT002: An Entity must be a class or record class

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

A struct or record struct is marked with `[Entity]`. The error is on the struct's name.

## Rule description

An Entity is a reference type: it is tracked by identity, passed around and updated in place, and Stamping sets its values through interfaces, which would act on a boxed copy of a struct. `[Entity]` therefore applies only to a class or record class, and DreamBig.Entities generates nothing for a struct. The compiler also reports CS0592 on the attribute, since `[Entity]` is not valid on a struct.

## How to fix

Declare the type as a `partial class` or `partial record class`, or remove `[Entity]` if the type is not an Entity.

```csharp
[Entity]
public partial record class Order(decimal Total);
```
