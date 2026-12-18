namespace DreamBig.Entities;

/// <summary>
/// Sets the Entity defaults: settings that apply to every <see cref="EntityAttribute">[Entity]</see> in this assembly
/// that does not set them itself.
/// </summary>
/// <remarks>
/// <para>
/// Each setting of an Entity is the first of these that is there: the value set on its <c>[Entity]</c>, the value set
/// here, the built-in default. Only a value you write counts as set, so <c>[Entity(UseActor = true)]</c> gets the Actor
/// members even when the Entity defaults have <c>UseActor = false</c>, although <see langword="true"/> is also the
/// built-in default.
/// </para>
/// <para>
/// Write it at most once per assembly, in any file. It does not mark any type as an Entity, and it does not reach
/// Entities in other assemblies, such as those of a project that references this one. It also does not change the
/// Member groups an Entity inherits from a base Entity.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// [assembly: EntityDefaults(IdType = typeof(long), UseActor = false)]
///
/// // long Id, CreatedAt, UpdatedAt
/// [Entity]
/// public partial class Order;
///
/// // long Id, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy
/// [Entity(UseActor = true)]
/// public partial class Invoice;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class EntityDefaultsAttribute : Attribute
{
    /// <summary>
    /// Gets or sets whether Entities get the Identity Member group: <c>Id</c> and <see cref="IHasId{TId}"/>.
    /// The built-in default is <see langword="true"/>. An Entity overrides it with <see cref="EntityAttribute.UseId"/>.
    /// </summary>
    public bool UseId { get; set; } = true;

    /// <summary>
    /// Gets or sets whether Entities get the Timestamps Member group: <c>CreatedAt</c>, <c>UpdatedAt</c> and
    /// <see cref="ITimestamped{TTimestamp}"/>. The built-in default is <see langword="true"/>. An Entity overrides it
    /// with <see cref="EntityAttribute.UseTimestamps"/>.
    /// </summary>
    public bool UseTimestamps { get; set; } = true;

    /// <summary>
    /// Gets or sets whether Entities get the Actor Member group: <c>CreatedBy</c>, <c>UpdatedBy</c> and
    /// <see cref="IActorStamped{TActor}"/>, and, on an Entity with Soft delete (<see cref="UseSoftDelete"/>),
    /// <c>DeletedBy</c> and <see cref="IDeletionActorStamped{TActor}"/>. The built-in default is
    /// <see langword="true"/>. An Entity overrides it with <see cref="EntityAttribute.UseActor"/>.
    /// </summary>
    public bool UseActor { get; set; } = true;

    /// <summary>
    /// Gets or sets whether Entities get the Soft delete Member group: <c>IsDeleted</c>, <c>DeletedAt</c> and
    /// <see cref="ISoftDeletable{TTimestamp}"/>, and, on an Entity that has the Actor Member group, <c>DeletedBy</c> and
    /// <see cref="IDeletionActorStamped{TActor}"/>. The built-in default is <see langword="false"/>. An Entity overrides
    /// it with <see cref="EntityAttribute.UseSoftDelete"/>.
    /// </summary>
    public bool UseSoftDelete { get; set; }

    /// <summary>
    /// Gets or sets whether Entities get the Concurrency token Member group: <c>RowVersion</c> and
    /// <see cref="IHasConcurrencyToken{TToken}"/>. The built-in default is <see langword="false"/>. An Entity overrides
    /// it with <see cref="EntityAttribute.UseConcurrencyToken"/>.
    /// </summary>
    public bool UseConcurrencyToken { get; set; }

    /// <summary>
    /// Gets or sets whether two instances of an Entity with the same Id are equal: Entities then get
    /// <see cref="IEquatable{T}"/>, <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> and <c>!=</c> based on their Id. The
    /// built-in default is <see langword="false"/>. An Entity overrides it with <see cref="EntityAttribute.UseIdEquality"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The hash code changes when an unsaved Entity gets its Id</b>, so add an Entity to a hashed collection only once
    /// it has its Id.
    /// </para>
    /// <para>
    /// An Entity that is a record (DBENT012) or has no Id (DBENT013) cannot have this equality, so it is an error there
    /// unless the Entity sets <see cref="EntityAttribute.UseIdEquality"/> to <see langword="false"/>.
    /// </para>
    /// </remarks>
    public bool UseIdEquality { get; set; }

    /// <summary>
    /// Gets or sets the type of <c>Id</c>, such as <c>typeof(long)</c>: any type a public property of the Entities can
    /// have. The built-in default is <see cref="Guid"/>. An Entity overrides it with <see cref="EntityAttribute.IdType"/>.
    /// </summary>
    /// <remarks>
    /// A reference type such as <see cref="string"/> gives a nullable <c>Id</c>, as on <c>[Entity]</c>. A type that no
    /// such property can have is an error here (DBENT015). One that only some Entities cannot have, such as an
    /// <see langword="internal"/> type on a <see langword="public"/> Entity, is an error on each of those, unless it sets
    /// its own. A type that DreamBig.Entities cannot see, because another source generator emits it or a
    /// <c>global using</c> for it, is an error here when an Entity relies on it (DBENT017).
    /// </remarks>
    public Type IdType { get; set; } = typeof(Guid);

    /// <summary>
    /// Gets or sets the type of <c>CreatedAt</c>, with <c>UpdatedAt</c> and <c>DeletedAt</c> as its nullable form:
    /// <see cref="DateTimeOffset"/> (the built-in default) or <see cref="DateTime"/>. Any other type is an error
    /// (DBENT005). An Entity overrides it with <see cref="EntityAttribute.TimestampType"/>.
    /// </summary>
    /// <remarks>
    /// A type that is found only through a <c>global using</c> that another source generator emits is an error here when
    /// an Entity relies on it (DBENT017).
    /// </remarks>
    public Type TimestampType { get; set; } = typeof(DateTimeOffset);

    /// <summary>
    /// Gets or sets the type of <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c>, such as your users' key type:
    /// any type a public property of the Entities can have, with the same rules as <see cref="IdType"/>. The built-in
    /// default is <see cref="string"/>. An Entity overrides it with <see cref="EntityAttribute.ActorType"/>.
    /// </summary>
    /// <remarks>These members are nullable, as on <c>[Entity]</c>.</remarks>
    public Type ActorType { get; set; } = typeof(string);

    /// <summary>
    /// Gets or sets the type of <c>RowVersion</c>, such as <c>typeof(uint)</c> or <c>typeof(long)</c>: any type a public
    /// property of the Entities can have, with the same rules as <see cref="IdType"/>. The built-in default is
    /// <see cref="byte"/>[]. An Entity overrides it with <see cref="EntityAttribute.ConcurrencyTokenType"/>.
    /// </summary>
    /// <remarks>
    /// A reference type gives a nullable member, as on <c>[Entity]</c>. Setting the type does not switch the group on;
    /// <see cref="UseConcurrencyToken"/> does.
    /// </remarks>
    public Type ConcurrencyTokenType { get; set; } = typeof(byte[]);

    /// <summary>
    /// Gets or sets whether every generated member is <see langword="virtual"/>, so that a subclass can override them,
    /// as the lazy-loading proxies of NHibernate do. The built-in default is <see langword="false"/>. An Entity
    /// overrides it with <see cref="EntityAttribute.Virtual"/>.
    /// </summary>
    /// <remarks>It has no effect on a <see langword="sealed"/> Entity, which no subclass can derive from.</remarks>
    public bool Virtual { get; set; }

    /// <summary>
    /// Gets or sets who can set the generated members directly. The built-in default is
    /// <see cref="SetterAccess.Public"/>. An Entity overrides it with <see cref="EntityAttribute.SetterAccess"/>.
    /// </summary>
    /// <remarks>
    /// The interfaces can set the members whatever you choose. <see cref="SetterAccess.Init"/> needs C# 9 and the type
    /// <c>System.Runtime.CompilerServices.IsExternalInit</c>; without them it is an error (DBENT007).
    /// </remarks>
    public SetterAccess SetterAccess { get; set; } = SetterAccess.Public;

    /// <summary>
    /// Gets or sets the Name template of <c>Id</c>: the name to generate it under, where <c>{Entity}</c> stands for
    /// the name of each Entity without type parameters. <c>"{Entity}Id"</c> gives <c>OrderId</c> on <c>Order</c> and
    /// <c>InvoiceId</c> on <c>Invoice</c>. The built-in default is <c>"Id"</c>. An Entity overrides it with
    /// <see cref="EntityAttribute.IdName"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="IHasId{TId}.Id"/> keeps its name and reads and sets the renamed member. <c>{Entity}</c> is the only
    /// placeholder; a template that does not give a valid C# identifier is an error (DBENT006), and so is a name
    /// that the Entity cannot give the member, such as its own name or that of another generated member (DBENT016).
    /// </remarks>
    public string IdName { get; set; } = "Id";

    /// <summary>
    /// Gets or sets the Name template of <c>CreatedAt</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"CreatedAt"</c>. An Entity overrides it with <see cref="EntityAttribute.CreatedAtName"/>.
    /// </summary>
    public string CreatedAtName { get; set; } = "CreatedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>UpdatedAt</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"UpdatedAt"</c>. An Entity overrides it with <see cref="EntityAttribute.UpdatedAtName"/>.
    /// </summary>
    public string UpdatedAtName { get; set; } = "UpdatedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>CreatedBy</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"CreatedBy"</c>. An Entity overrides it with <see cref="EntityAttribute.CreatedByName"/>.
    /// </summary>
    public string CreatedByName { get; set; } = "CreatedBy";

    /// <summary>
    /// Gets or sets the Name template of <c>UpdatedBy</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"UpdatedBy"</c>. An Entity overrides it with <see cref="EntityAttribute.UpdatedByName"/>.
    /// </summary>
    public string UpdatedByName { get; set; } = "UpdatedBy";

    /// <summary>
    /// Gets or sets the Name template of <c>IsDeleted</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"IsDeleted"</c>. An Entity overrides it with <see cref="EntityAttribute.IsDeletedName"/>.
    /// </summary>
    public string IsDeletedName { get; set; } = "IsDeleted";

    /// <summary>
    /// Gets or sets the Name template of <c>DeletedAt</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"DeletedAt"</c>. An Entity overrides it with <see cref="EntityAttribute.DeletedAtName"/>.
    /// </summary>
    public string DeletedAtName { get; set; } = "DeletedAt";

    /// <summary>
    /// Gets or sets the Name template of <c>DeletedBy</c>, with the same rules as <see cref="IdName"/>. The built-in
    /// default is <c>"DeletedBy"</c>. An Entity overrides it with <see cref="EntityAttribute.DeletedByName"/>.
    /// </summary>
    public string DeletedByName { get; set; } = "DeletedBy";

    /// <summary>
    /// Gets or sets the Name template of the Concurrency token, with the same rules as <see cref="IdName"/>. The
    /// built-in default is <c>"RowVersion"</c>. An Entity overrides it with
    /// <see cref="EntityAttribute.ConcurrencyTokenName"/>.
    /// </summary>
    public string ConcurrencyTokenName { get; set; } = "RowVersion";
}
