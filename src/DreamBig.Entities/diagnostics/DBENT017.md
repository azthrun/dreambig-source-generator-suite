# DBENT017: A setting has a type that another source generator emits

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`IdType`, `TimestampType`, `ActorType` or `ConcurrencyTokenType`, on an `[Entity]` or on the `[assembly: EntityDefaults]`, is a type that another source generator emits, or is built from one, such as `List<CustomerKey>`. The error is on the argument.

```csharp
// Another source generator emits: public readonly struct CustomerKey { ... }
[Entity(IdType = typeof(CustomerKey))] // DBENT017: the generated Id is a Guid
public partial class Customer;
```

The message names where the setting is, and the type that is used instead:

- An Entity: "The Entity 'Customer' has IdType 'CustomerKey', but DreamBig.Entities uses 'System.Guid' instead because another source generator emits the type and DreamBig.Entities cannot see it; declare the type in your project or in an assembly it references, or use another type".
- The Entity defaults: "The Entity defaults have IdType 'CustomerKey', but DreamBig.Entities uses 'System.Guid' instead because another source generator emits the type and DreamBig.Entities cannot see it; declare the type in your project or in an assembly it references, or use another type".

## Rule description

Source generators cannot see each other's output. The compiler finds the type, but for DreamBig.Entities it does not exist, so the generated members get the type they would have without the setting: that of the Entity defaults, or the built-in one.

- The error is there only when the setting decides the type of a Member group the Entity gets. With `UseId = false`, `IdType` does nothing.
- The Entity defaults give one error, however many Entities use the setting.
- A member of your own with the type, such as `public CustomerKey Id { get; set; }`, gets no error beside this one. Without the setting, it gives [DBENT009](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT009.md).
- A type that does not exist at all is reported by the compiler, not by this rule.
- Some generators emit fixed types, such as attributes, before the others run. Those can be seen, so you can use them.

An analyzer in the package reports this, not the generator. If you turn analyzers off, for example with `<RunAnalyzers>false</RunAnalyzers>`, you do not get the error, and the members still have the other type.

## How to fix

Do one of these:

- Declare the type in your project. Many generators add to a type that you declare `partial`, and then your declaration is enough: `public readonly partial struct CustomerKey;`.
- Move the type, with the generator that emits it, to another project, and reference that.
- Use another type. A `TimestampType` can only be `DateTimeOffset` or `DateTime` ([DBENT005](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT005.md)).
- Switch the Member group off, such as with `UseId = false`, and declare its members yourself.
