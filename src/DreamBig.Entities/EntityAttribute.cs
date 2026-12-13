namespace DreamBig.Entities;

/// <summary>
/// Marks a <see langword="partial"/> class or <see langword="partial"/> record class as an Entity. DreamBig.Entities
/// then generates its common members into another part of the type, so the Entity declares only its own members.
/// </summary>
/// <remarks>
/// <para>
/// By default an Entity gets these public properties, each with a <see langword="get"/> and a <see langword="set"/> accessor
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
/// Switch a Member group off with <see cref="UseId"/>, <see cref="UseTimestamps"/> or <see cref="UseActor"/>, and
/// change its type with <see cref="IdType"/>, <see cref="TimestampType"/> or <see cref="ActorType"/>.
/// </para>
/// <para>
/// To change a setting for every Entity in the assembly, set it once on
/// <see cref="EntityDefaultsAttribute">[assembly: EntityDefaults]</see>. A setting you write on <c>[Entity]</c>
/// overrides the Entity defaults, also when you write its built-in default; one you leave out comes from the Entity
/// defaults, and only if it is not set there either does it have the default described here.
/// </para>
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
///
/// [Entity(IdType = typeof(long), UseActor = false)]
/// public partial class Product
/// {
///     public decimal Price { get; set; }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class EntityAttribute : Attribute
{
    /// <summary>
    /// Gets or sets whether the Entity gets the Identity Member group: <c>Id</c> and <see cref="IHasId{TId}"/>.
    /// <see langword="true"/> by default; set it to <see langword="false"/> for an Entity without an identifier of its
    /// own, such as a join table or one with a composite key.
    /// </summary>
    public bool UseId { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the Entity gets the Timestamps Member group: <c>CreatedAt</c>, <c>UpdatedAt</c> and
    /// <see cref="ITimestamped{TTimestamp}"/>. <see langword="true"/> by default.
    /// </summary>
    public bool UseTimestamps { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the Entity gets the Actor Member group: <c>CreatedBy</c>, <c>UpdatedBy</c> and
    /// <see cref="IActorStamped{TActor}"/>. <see langword="true"/> by default.
    /// </summary>
    public bool UseActor { get; set; } = true;

    /// <summary>
    /// Gets or sets the type of <c>Id</c>, such as <c>typeof(long)</c>: any type a public property of the
    /// Entity can have, <see cref="Guid"/> by default.
    /// </summary>
    /// <remarks>
    /// The Entity implements <see cref="IHasId{TId}"/> with the same type. A reference type such as
    /// <see cref="string"/> gives a nullable <c>Id</c> (<c>string?</c>, <c>IHasId&lt;string?&gt;</c>), since a new
    /// Entity has no identifier until your code or your database assigns one.
    /// </remarks>
    public Type IdType { get; set; } = typeof(Guid);

    /// <summary>
    /// Gets or sets the type of <c>CreatedAt</c>, with <c>UpdatedAt</c> as its nullable form:
    /// <see cref="DateTimeOffset"/> (the default) or <see cref="DateTime"/>. Any other type is an error (DBENT005).
    /// </summary>
    /// <remarks>The Entity implements <see cref="ITimestamped{TTimestamp}"/> with the same type.</remarks>
    public Type TimestampType { get; set; } = typeof(DateTimeOffset);

    /// <summary>
    /// Gets or sets the type of <c>CreatedBy</c> and <c>UpdatedBy</c>, such as your users' key type: any type a
    /// public property of the Entity can have, <see cref="string"/> by default.
    /// </summary>
    /// <remarks>
    /// Both members are nullable, since an actor may be unknown: <c>typeof(Guid)</c> gives <c>Guid?</c> members, and
    /// the Entity implements <see cref="IActorStamped{TActor}"/> as <c>IActorStamped&lt;Guid?&gt;</c>.
    /// </remarks>
    public Type ActorType { get; set; } = typeof(string);
}
