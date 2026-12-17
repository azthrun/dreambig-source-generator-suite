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
/// With <see cref="UseSoftDelete"/> it also gets Soft delete: <c>IsDeleted</c> (<see cref="bool"/>) and
/// <c>DeletedAt</c> (<see cref="DateTimeOffset"/>?), through <see cref="ISoftDeletable{TTimestamp}"/>, and, if it has the
/// Actor group, <c>DeletedBy</c> (<see cref="string"/>?), through <see cref="IDeletionActorStamped{TActor}"/>.
/// </para>
/// <para>
/// With <see cref="UseConcurrencyToken"/> it also gets a Concurrency token: <c>RowVersion</c> (<see cref="byte"/>[]?),
/// through <see cref="IHasConcurrencyToken{TToken}"/>.
/// </para>
/// <para>
/// With <see cref="UseIdEquality"/> two instances with the same Id are equal.
/// </para>
/// <para>
/// Switch a Member group off with <see cref="UseId"/>, <see cref="UseTimestamps"/> or <see cref="UseActor"/>, and
/// change its type with <see cref="IdType"/>, <see cref="TimestampType"/>, <see cref="ActorType"/> or
/// <see cref="ConcurrencyTokenType"/>. Nothing is generated for an Entity whose members would have a type that is an
/// error to use, one marked <c>[Obsolete("...", true)]</c>, unless the Entity is obsolete itself. When only an obsolete base
/// Entity names the type, the derived Entity's code is generated and contains the compiler's error.
/// </para>
/// <para>
/// Rename a member with its Name template: <see cref="IdName"/>, <see cref="CreatedAtName"/>,
/// <see cref="UpdatedAtName"/>, <see cref="CreatedByName"/>, <see cref="UpdatedByName"/>, <see cref="IsDeletedName"/>,
/// <see cref="DeletedAtName"/>, <see cref="DeletedByName"/> or <see cref="ConcurrencyTokenName"/>. The interfaces keep
/// their own names and reach the renamed members, so code written against them does not change.
/// </para>
/// <para>
/// Make all members <see langword="virtual"/> with <see cref="Virtual"/>, and choose who can set them directly with
/// <see cref="SetterAccess"/>. The interfaces can always set them.
/// </para>
/// <para>
/// A member the Entity already has under the name of one of these, its own or inherited from a base class, is kept. One
/// of the same type that the Entity can read and set takes the generated member's place, and the interface reaches it.
/// That gives a warning (DBENT008), unless the member is inherited from or through a base class that is an Entity. Any
/// other is an error (DBENT009), and the Entity does not get the interface of that Member group, unless it implements
/// that interface member explicitly itself.
/// </para>
/// <para>
/// An Entity can derive from another Entity, also one in another assembly. It then gets only the Member groups that its
/// base Entity lacks, and the inherited ones keep the types and names they have there: setting another type or name is
/// an error (DBENT010), and switching an inherited group off has no effect and gives a warning (DBENT011).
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
/// generic. It cannot be a struct, record struct or static class, neither it nor a type containing it can have the
/// <c>file</c> modifier, and its project needs C# 8 or later.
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
    /// <see cref="IActorStamped{TActor}"/>, and, on an Entity with Soft delete (<see cref="UseSoftDelete"/>),
    /// <c>DeletedBy</c> and <see cref="IDeletionActorStamped{TActor}"/>. <see langword="true"/> by default.
    /// </summary>
    public bool UseActor { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the Entity gets the Soft delete Member group: <c>IsDeleted</c>, <c>DeletedAt</c> and
    /// <see cref="ISoftDeletable{TTimestamp}"/>, for an Entity that is marked as deleted instead of being removed.
    /// <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    /// <c>DeletedAt</c> is the nullable form of <see cref="TimestampType"/>, also when <see cref="UseTimestamps"/> is
    /// <see langword="false"/>. An Entity that has the Actor Member group (<see cref="UseActor"/>) also gets
    /// <c>DeletedBy</c>, of the <see cref="ActorType"/>, and <see cref="IDeletionActorStamped{TActor}"/>.
    /// DreamBig.Entities only declares these members: marking an Entity as deleted and leaving deleted ones out of
    /// queries stay with your code.
    /// </remarks>
    public bool UseSoftDelete { get; set; }

    /// <summary>
    /// Gets or sets whether the Entity gets the Concurrency token Member group: <c>RowVersion</c> and
    /// <see cref="IHasConcurrencyToken{TToken}"/>. <see langword="false"/> by default; set it to <see langword="true"/>
    /// for an Entity that several people or processes may save at the same time.
    /// </summary>
    /// <remarks>
    /// DreamBig.Entities only declares the member and adds no mapping attribute, so configure it as the concurrency
    /// token or row version in your ORM, or compare it in your own SQL.
    /// </remarks>
    public bool UseConcurrencyToken { get; set; }

    /// <summary>
    /// Gets or sets whether two instances of the Entity with the same Id are equal: it then gets
    /// <see cref="IEquatable{T}"/>, <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> and <c>!=</c> based on its Id.
    /// <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    /// <para>
    /// While its Id is still <see langword="default"/>, as before it is first saved, an Entity is equal only to itself.
    /// An instance of a subclass, such as a lazy-loading proxy, is equal to one of the Entity with the same Id.
    /// </para>
    /// <para>
    /// Ids are compared with the equality of their own type (<see cref="EqualityComparer{T}.Default"/>). Arrays compare
    /// by reference, so with an <see cref="IdType"/> such as <c>byte[]</c> two different arrays with the same content are
    /// not the same Id.
    /// </para>
    /// <para>
    /// <b>The hash code changes when an unsaved Entity gets its Id.</b> A <see cref="HashSet{T}"/> or
    /// <see cref="Dictionary{TKey, TValue}"/> that already holds the Entity then no longer finds it, so add it only once
    /// it has its Id.
    /// </para>
    /// <para>
    /// The Entity needs an Id (an error otherwise, DBENT013) and cannot be a record, which has value equality of its own
    /// (DBENT012). If it already has an <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> or <c>!=</c> that this would
    /// replace, its own or an <c>Equals</c> or <c>GetHashCode</c> from a base class, that is kept, no equality is
    /// generated, and there is a warning (DBENT014). The same happens when something else of the Entity, such as a type
    /// parameter, is named <c>Equals</c>, <c>GetHashCode</c>, <c>op_Equality</c> or <c>op_Inequality</c>.
    /// </para>
    /// <para>
    /// Only the topmost Entity of a hierarchy gets the equality, and the Entities that derive from it inherit it. Setting
    /// something else on one of those has no effect and gives a warning (DBENT011).
    /// </para>
    /// </remarks>
    public bool UseIdEquality { get; set; }

    /// <summary>
    /// Gets or sets the type of <c>Id</c>, such as <c>typeof(long)</c>: any type a public property of the
    /// Entity can have, <see cref="Guid"/> by default.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A type that no such property can have is an error (DBENT015): <c>void</c>, a generic type without its type
    /// arguments such as <c>List&lt;&gt;</c>, a static class, a <c>ref struct</c> such as <c>Span&lt;int&gt;</c>,
    /// <c>TypedReference</c>, a pointer or function pointer or a type built from one, and <c>dynamic</c> or a type built
    /// from it. So are a <c>file</c> type and a type less accessible than the Entity. A type that DreamBig.Entities
    /// cannot see, because another source generator emits it or a <c>global using</c> for it, is an error too (DBENT017).
    /// </para>
    /// <para>
    /// The Entity implements <see cref="IHasId{TId}"/> with the same type. A reference type such as
    /// <see cref="string"/> gives a nullable <c>Id</c> (<c>string?</c>, <c>IHasId&lt;string?&gt;</c>), since a new
    /// Entity has no identifier until your code or your database assigns one.
    /// </para>
    /// </remarks>
    public Type IdType { get; set; } = typeof(Guid);

    /// <summary>
    /// Gets or sets the type of <c>CreatedAt</c>, with <c>UpdatedAt</c> and <c>DeletedAt</c> as its nullable form:
    /// <see cref="DateTimeOffset"/> (the default) or <see cref="DateTime"/>. Any other type is an error (DBENT005).
    /// </summary>
    /// <remarks>
    /// The Entity implements <see cref="ITimestamped{TTimestamp}"/> and <see cref="ISoftDeletable{TTimestamp}"/>, each
    /// when it has that Member group, with the same type. A type that is found only through a <c>global using</c> that
    /// another source generator emits is an error (DBENT017).
    /// </remarks>
    public Type TimestampType { get; set; } = typeof(DateTimeOffset);

    /// <summary>
    /// Gets or sets the type of <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c>, such as your users' key type:
    /// any type a public property of the Entity can have, with the same rules as <see cref="IdType"/>,
    /// <see cref="string"/> by default.
    /// </summary>
    /// <remarks>
    /// These members are nullable, since an actor may be unknown: <c>typeof(Guid)</c> gives <c>Guid?</c> members, and
    /// the Entity implements <see cref="IActorStamped{TActor}"/> as <c>IActorStamped&lt;Guid?&gt;</c>, and
    /// <see cref="IDeletionActorStamped{TActor}"/> likewise when it has <c>DeletedBy</c>.
    /// </remarks>
    public Type ActorType { get; set; } = typeof(string);

    /// <summary>
    /// Gets or sets the type of <c>RowVersion</c>, such as <c>typeof(uint)</c> for PostgreSQL's <c>xmin</c> or
    /// <c>typeof(long)</c> for a version number: any type a public property of the Entity can have, with the
    /// same rules as <see cref="IdType"/>, <see cref="byte"/>[] by default, which fits SQL Server's <c>rowversion</c>.
    /// </summary>
    /// <remarks>
    /// The Entity implements <see cref="IHasConcurrencyToken{TToken}"/> with the same type. A reference type gives a
    /// nullable member (<c>byte[]?</c>, <c>IHasConcurrencyToken&lt;byte[]?&gt;</c>), since a new Entity has no token
    /// until your code or your database assigns one. It has no effect while <see cref="UseConcurrencyToken"/> is
    /// <see langword="false"/>.
    /// </remarks>
    public Type ConcurrencyTokenType { get; set; } = typeof(byte[]);

    /// <summary>
    /// Gets or sets whether every generated member is <see langword="virtual"/>, so that a subclass can override them,
    /// as the lazy-loading proxies of NHibernate do. <see langword="false"/> by default.
    /// </summary>
    /// <remarks>It has no effect on a <see langword="sealed"/> Entity, which no subclass can derive from.</remarks>
    public bool Virtual { get; set; }

    /// <summary>
    /// Gets or sets who can set the generated members directly: <see cref="SetterAccess.Public"/> (the default),
    /// <see cref="SetterAccess.Protected"/>, <see cref="SetterAccess.Private"/> or <see cref="SetterAccess.Init"/>.
    /// </summary>
    /// <remarks>
    /// The interfaces, such as <see cref="ITimestamped{TTimestamp}"/>, can set the members whatever you choose, so code
    /// that stamps Entities through them does not change. <see cref="SetterAccess.Init"/> needs C# 9 and the type
    /// <c>System.Runtime.CompilerServices.IsExternalInit</c>; without them it is an error (DBENT007).
    /// </remarks>
    public SetterAccess SetterAccess { get; set; } = SetterAccess.Public;

    /// <summary>
    /// Gets or sets the Name template of <c>Id</c>: the name to generate it under, where <c>{Entity}</c> stands for
    /// the Entity's name without type parameters. <c>"{Entity}Id"</c> gives <c>OrderId</c> on <c>Order</c>.
    /// <c>"Id"</c> by default.
    /// </summary>
    /// <remarks>
    /// <see cref="IHasId{TId}.Id"/> keeps its name and reads and sets the renamed member. <c>{Entity}</c> is the only
    /// placeholder; a template that does not give a valid C# identifier is an error (DBENT006), and so is a name
    /// that the Entity cannot give the member, such as its own name or that of another generated member (DBENT016).
    /// </remarks>
    public string IdName { get; set; } = "Id";

    /// <summary>
    /// Gets or sets the Name template of <c>CreatedAt</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"CreatedAt"</c> by default.
    /// </summary>
    /// <remarks><see cref="ITimestamped{TTimestamp}.CreatedAt"/> keeps its name and reads and sets the renamed member.</remarks>
    public string CreatedAtName { get; set; } = "CreatedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>UpdatedAt</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"UpdatedAt"</c> by default.
    /// </summary>
    /// <remarks><see cref="ITimestamped{TTimestamp}.UpdatedAt"/> keeps its name and reads and sets the renamed member.</remarks>
    public string UpdatedAtName { get; set; } = "UpdatedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>CreatedBy</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"CreatedBy"</c> by default.
    /// </summary>
    /// <remarks><see cref="IActorStamped{TActor}.CreatedBy"/> keeps its name and reads and sets the renamed member.</remarks>
    public string CreatedByName { get; set; } = "CreatedBy";

    /// <summary>
    /// Gets or sets the Name template of <c>UpdatedBy</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"UpdatedBy"</c> by default.
    /// </summary>
    /// <remarks><see cref="IActorStamped{TActor}.UpdatedBy"/> keeps its name and reads and sets the renamed member.</remarks>
    public string UpdatedByName { get; set; } = "UpdatedBy";

    /// <summary>
    /// Gets or sets the Name template of <c>IsDeleted</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"IsDeleted"</c> by default.
    /// </summary>
    /// <remarks><see cref="ISoftDeletable{TTimestamp}.IsDeleted"/> keeps its name and reads and sets the renamed member.</remarks>
    public string IsDeletedName { get; set; } = "IsDeleted";

    /// <summary>
    /// Gets or sets the Name template of <c>DeletedAt</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"DeletedAt"</c> by default.
    /// </summary>
    /// <remarks><see cref="ISoftDeletable{TTimestamp}.DeletedAt"/> keeps its name and reads and sets the renamed member.</remarks>
    public string DeletedAtName { get; set; } = "DeletedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>DeletedBy</c>, with the same rules as <see cref="IdName"/>.
    /// <c>"DeletedBy"</c> by default.
    /// </summary>
    /// <remarks><see cref="IDeletionActorStamped{TActor}.DeletedBy"/> keeps its name and reads and sets the renamed member.</remarks>
    public string DeletedByName { get; set; } = "DeletedBy";

    /// <summary>
    /// Gets or sets the Name template of the Concurrency token, with the same rules as <see cref="IdName"/>.
    /// <c>"RowVersion"</c> by default.
    /// </summary>
    /// <remarks>
    /// <see cref="IHasConcurrencyToken{TToken}.ConcurrencyToken"/> reads and sets the member whatever its name.
    /// </remarks>
    public string ConcurrencyTokenName { get; set; } = "RowVersion";
}
