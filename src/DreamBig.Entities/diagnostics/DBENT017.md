# DBENT017: A setting needs a type or global using that another source generator emits

| Property | Value |
| --- | --- |
| Severity | Error |
| Category | Usage |
| Product | DreamBig.Entities |

## Cause

`IdType`, `TimestampType`, `ActorType` or `ConcurrencyTokenType`, on an `[Entity]` or on the `[assembly: EntityDefaults]`, is a type that another source generator emits, or is built from one, such as `List<CustomerKey>`. Or the type exists, but the setting finds it only through a `global using` that another source generator emits. The error is on the argument.

```csharp
// Another source generator emits: public readonly struct CustomerKey { ... }
[Entity(IdType = typeof(CustomerKey))] // DBENT017: the generated Id is a Guid
public partial class Customer;

// Another source generator emits: global using Key = System.Int32;
[Entity(IdType = typeof(Key))] // DBENT017: the generated Id is a Guid
public partial class Order;
```

The message names where the setting is, and the type that is used instead:

- An Entity: "The Entity 'Customer' has IdType 'CustomerKey', but DreamBig.Entities uses 'System.Guid' instead because the setting needs a type or global using that another source generator emits, which DreamBig.Entities cannot see; declare the type in your project or in an assembly it references; for a global using, use the type's full name or write the using in your project (an alias under another name); or use another type".
- The Entity defaults: "The Entity defaults have IdType 'CustomerKey', but DreamBig.Entities uses 'System.Guid' instead because the setting needs a type or global using that another source generator emits, which DreamBig.Entities cannot see; declare the type in your project or in an assembly it references; for a global using, use the type's full name or write the using in your project (an alias under another name); or use another type".

Parts of the message depend on the type:

- When all of it comes from referenced assemblies, only a `global using` can be missing: "The Entity 'Order' has IdType 'int', but DreamBig.Entities uses 'System.Guid' instead because the setting needs a global using that another source generator emits, which DreamBig.Entities cannot see; use the type's full name or write the using in your project (an alias under another name)".
- When it is the type that the members get without the setting, the message says "ignores the setting" in place of "uses 'System.Guid' instead".
- For a `TimestampType` other than `DateTimeOffset` and `DateTime`, it ends with "use System.DateTimeOffset or System.DateTime".

## Rule description

Source generators cannot see each other's output. The compiler finds the type, but for DreamBig.Entities the type, or the `global using` that leads to it, does not exist, so the generated members get the type they would have without the setting: that of the Entity defaults, or the built-in one.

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
- For a `global using`, use the type's full name, such as `typeof(System.Guid)`, or write the using in your project too. An alias needs another name there: the same alias twice is the compiler's error CS1537.
- Use another type. A `TimestampType` can only be `DateTimeOffset` or `DateTime` ([DBENT005](https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/DBENT005.md)).
- Switch the Member group off, such as with `UseId = false`, and declare its members yourself.
