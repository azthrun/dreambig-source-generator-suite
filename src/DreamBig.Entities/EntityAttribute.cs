namespace DreamBig.Entities;

/// <summary>
/// Marks a <see langword="partial"/> class or <see langword="partial"/> record class as an Entity. DreamBig.Entities
/// then generates its common members into another part of the type, so the Entity declares only its own members.
/// </summary>
/// <remarks>
/// <para>
/// An Entity gets these public properties, each with a <see langword="get"/> and a <see langword="set"/> accessor
/// and no initial value:
/// </para>
/// <list type="bullet">
/// <item><description>Identity: <c>Id</c> (<see cref="Guid"/>), through <see cref="IHasId{TId}"/>.</description></item>
/// <item><description>Timestamps: <c>CreatedAt</c> (<see cref="DateTimeOffset"/>) and <c>UpdatedAt</c>
/// (<see cref="DateTimeOffset"/>?), through <see cref="ITimestamped{TTimestamp}"/>.</description></item>
/// <item><description>Actor: <c>CreatedBy</c> and <c>UpdatedBy</c> (<see cref="string"/>?), through
/// <see cref="IActorStamped{TActor}"/>.</description></item>
/// </list>
/// <para>
/// DreamBig.Entities only declares these members; it never sets their values. Set them in your own code, for example
/// in one hook that runs when Entities are saved and works through the interfaces. The Entity may be nested or
/// generic. It cannot be a struct or record struct, neither it nor a type containing it can have the <c>file</c>
/// modifier, and its project needs C# 8 or later.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// [Entity]
/// public partial class Order
/// {
///     public decimal Total { get; set; }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class EntityAttribute : Attribute;
