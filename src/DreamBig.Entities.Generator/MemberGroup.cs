namespace DreamBig.Entities.Generator;

/// <summary>A Member group: the interface that exposes it, as implemented by the Entity, and its members.</summary>
/// <param name="Interface">The interface's name, <c>global::</c>-qualified, without type parameters.</param>
/// <param name="TypeParameter">The interface's type parameter, for the <c>cref</c> in each member's docs.</param>
/// <param name="Type">The type from the group's setting.</param>
/// <param name="Members">The group's members, in the order they are emitted.</param>
internal sealed record MemberGroup(string Interface, string TypeParameter, SettingType Type, EquatableArray<MemberSpec> Members)
{
    // The interface of each group, which also identifies the group.
    public const string Identity = "global::DreamBig.Entities.IHasId";
    public const string Timestamps = "global::DreamBig.Entities.ITimestamped";
    public const string Actor = "global::DreamBig.Entities.IActorStamped";
    public const string SoftDelete = "global::DreamBig.Entities.ISoftDeletable";
    public const string DeletionActor = "global::DreamBig.Entities.IDeletionActorStamped";
    public const string ConcurrencyToken = "global::DreamBig.Entities.IHasConcurrencyToken";

    /// <summary>The type argument the Entity implements the interface with; it differs from <see cref="Type"/> at most in nullability.</summary>
    public string TypeArgument { get; init; } = Type.Name;

    /// <summary>Whether the Entity implements the interface: not when a member it already has cannot stand in for the group's own.</summary>
    public bool ImplementsInterface { get; init; } = true;

    /// <summary>The interface with its type argument, e.g. <c>global::DreamBig.Entities.IHasId&lt;long&gt;</c>.</summary>
    public string ImplementedInterface => $"{Interface}<{TypeArgument}>";

    /// <summary>Whether the generated code names <see cref="Type"/>: not when the Entity has all the members and does not get the interface.</summary>
    public bool UsesType => ImplementsInterface || Members.Any(member => member.IsGenerated);

    /// <summary>
    /// The IDs under which the compiler reports a member that a forwarder reaches as experimental, in the generated code;
    /// see <see cref="MemberSpec.ExperimentalIds"/>.
    /// </summary>
    public IEnumerable<string> ForwardedExperimentalIds => Members.Where(HasForwarder).SelectMany(member => member.ExperimentalIds);

    /// <summary>Whether the generated code reaches the member through an explicit implementation of the interface's.</summary>
    public bool HasForwarder(MemberSpec member) => member.NeedsForwarder && ImplementsInterface;

    /// <summary>What tells whether an interface of the Entity is this one to C#; see <see cref="ListedInterface"/>.</summary>
    public string Key => $"{Interface}<{Type.KeyName}>";

    /// <summary>The <see cref="TypeNames.ComparisonKey"/> of the interface, e.g. <c>DreamBig.Entities.IHasId{System.Int64}</c>.</summary>
    public string ComparisonKey => $"{Interface.Substring("global::".Length)}{{{Type.SignatureKey}}}";

    /// <summary>The names of the interface's members that have another name on the Entity, separated by spaces, or <see langword="null"/> when there are none.</summary>
    public string? RenamedMembers =>
        string.Join(" ", Members.Where(member => member.Name != member.InterfaceName).Select(member => member.InterfaceName)) is { Length: > 0 } names ? names : null;

    /// <summary>The setting that gives <see cref="Type"/>.</summary>
    public string TypeSetting => Interface switch
    {
        Identity => DeclaredSettings.IdTypeSetting,
        Timestamps or SoftDelete => DeclaredSettings.TimestampTypeSetting,
        Actor or DeletionActor => DeclaredSettings.ActorTypeSetting,
        ConcurrencyToken => DeclaredSettings.ConcurrencyTokenTypeSetting,
        _ => throw new InvalidOperationException($"No setting is known for the interface {Interface}."),
    };

    /// <summary>The setting that gives the type of one of the group's members, or <see langword="null"/> for <c>IsDeleted</c>, which is always a <c>bool</c>.</summary>
    public string? TypeSettingOf(MemberSpec member) => Interface == SoftDelete && member.InterfaceName == "IsDeleted" ? null : TypeSetting;

    /// <summary>
    /// The group with the nullability that the Entity already has the interface with. Its members keep their types, so
    /// the interface can then return <see langword="null"/> for a type that does not allow it.
    /// </summary>
    /// <param name="typeArgument">The interface's type argument on the Entity; it differs from the group's at most in nullability.</param>
    public MemberGroup WithNullabilityOf(string typeArgument) => this with
    {
        TypeArgument = typeArgument,
        Members = new([.. Members.Select(member => member.Type == TypeArgument ? member with { InterfaceType = typeArgument } : member)]),
    };

    /// <summary>
    /// The Member groups the settings leave on, in the order they are emitted: each one's interface goes on the base
    /// list and its members into the body. Soft delete is two entries, since <c>DeletedBy</c> has an interface of its own.
    /// </summary>
    public static IEnumerable<MemberGroup> From(EntitySettings settings)
    {
        if (settings.IdType is { Name: var id } idType)
        {
            yield return new(
                Identity,
                "TId",
                idType,
                new([
                    new(
                        "Gets or sets the identifier of this Entity.",
                        "Your code or your database assigns it; DreamBig.Entities only declares it.",
                        id,
                        idType.SignatureKey,
                        "Id",
                        settings.IdName),
                ]));
        }

        if (settings.TimestampType is { Name: var timestamp } timestampType)
        {
            yield return new(
                Timestamps,
                "TTimestamp",
                timestampType,
                new([
                    new(
                        "Gets or sets when this Entity was created.",
                        "Set it when the Entity is first saved; DreamBig.Entities only declares it.",
                        timestamp,
                        timestampType.SignatureKey,
                        "CreatedAt",
                        settings.CreatedAtName),
                    new(
                        "Gets or sets when this Entity was last updated, or <see langword=\"null\"/> if it never was.",
                        "Set it whenever the Entity is saved again; DreamBig.Entities only declares it.",
                        timestamp + "?",
                        TypeNames.KeyOfNullable(timestampType.SignatureKey),
                        "UpdatedAt",
                        settings.UpdatedAtName),
                ]));
        }

        if (settings.ActorType is { Name: var actor } actorType)
        {
            yield return new(
                Actor,
                "TActor",
                actorType,
                new([
                    new(
                        "Gets or sets who created this Entity, or <see langword=\"null\"/> if that is not known.",
                        "Set it when the Entity is first saved; DreamBig.Entities only declares it.",
                        actor,
                        actorType.SignatureKey,
                        "CreatedBy",
                        settings.CreatedByName),
                    new(
                        "Gets or sets who last updated this Entity, or <see langword=\"null\"/> if that is not known.",
                        "Set it whenever the Entity is saved again; DreamBig.Entities only declares it.",
                        actor,
                        actorType.SignatureKey,
                        "UpdatedBy",
                        settings.UpdatedByName),
                ]));
        }

        if (settings.DeletionTimestampType is { Name: var deletionTimestamp } deletionTimestampType)
        {
            yield return new(
                SoftDelete,
                "TTimestamp",
                deletionTimestampType,
                new([
                    new(
                        "Gets or sets whether this Entity is deleted.",
                        "Set it instead of removing the Entity; DreamBig.Entities only declares it.",
                        "bool",
                        "System.Boolean",
                        "IsDeleted",
                        settings.IsDeletedName),
                    new(
                        "Gets or sets when this Entity was deleted, or <see langword=\"null\"/> if it is not deleted.",
                        "Set it when the Entity is marked as deleted; DreamBig.Entities only declares it.",
                        deletionTimestamp + "?",
                        TypeNames.KeyOfNullable(deletionTimestampType.SignatureKey),
                        "DeletedAt",
                        settings.DeletedAtName),
                ]));
        }

        if (settings.DeletionActorType is { Name: var deletionActor } deletionActorType)
        {
            yield return new(
                DeletionActor,
                "TActor",
                deletionActorType,
                new([
                    new(
                        "Gets or sets who deleted this Entity, or <see langword=\"null\"/> if it is not deleted or that is not known.",
                        "Set it when the Entity is marked as deleted; DreamBig.Entities only declares it.",
                        deletionActor,
                        deletionActorType.SignatureKey,
                        "DeletedBy",
                        settings.DeletedByName),
                ]));
        }

        if (settings.ConcurrencyTokenType is { Name: var token } tokenType)
        {
            yield return new(
                ConcurrencyToken,
                "TToken",
                tokenType,
                new([
                    new(
                        "Gets or sets the Concurrency token of this Entity: a value that changes every time the Entity is saved, so that a save based on outdated data can be detected.",
                        "Your code or your database assigns it; DreamBig.Entities only declares it.",
                        token,
                        tokenType.SignatureKey,
                        "ConcurrencyToken",
                        settings.ConcurrencyTokenName),
                ]));
        }
    }
}

/// <summary>One member of a Member group: its docs, its type, and its names on the interface and on the Entity.</summary>
/// <param name="Summary">The XML doc summary: what the member holds.</param>
/// <param name="SetBy">The start of the XML doc remarks: who sets the member.</param>
/// <param name="Type">The member's type, <c>global::</c>-qualified.</param>
/// <param name="TypeKey">What tells whether a signature with that type is the same to C#; see <see cref="SettingType.SignatureKey"/>.</param>
/// <param name="InterfaceName">The name of the interface's member that exposes it.</param>
/// <param name="Name">The member's name on the Entity, keywords escaped.</param>
internal sealed record MemberSpec(string Summary, string SetBy, string Type, string TypeKey, string InterfaceName, string Name)
{
    /// <summary>The type of the interface's member, which can differ from <see cref="Type"/> in nullability.</summary>
    public string InterfaceType { get; init; } = Type;

    /// <summary>Whether the generator declares the member: not when the Entity already has it.</summary>
    public bool IsGenerated { get; init; } = true;

    /// <summary>Whether the interface needs an explicit implementation to reach or set the member.</summary>
    public bool NeedsForwarder { get; init; } = Name != InterfaceName;

    /// <summary>Whether the member's type differs from <see cref="InterfaceType"/> in nullability, which the forwarder then has to ignore.</summary>
    public bool IgnoresNullability { get; init; }

    /// <summary>Whether the member is obsolete, which the forwarder then has to be too, so that using it gives no warning or error.</summary>
    public bool IsObsolete { get; init; }

    /// <summary>
    /// The IDs under which the compiler reports a use of the member as experimental, which the generated file disables
    /// when it has a forwarder for the member.
    /// </summary>
    public EquatableArray<string> ExperimentalIds { get; init; }

    /// <summary>Whether the Entity itself has an explicit implementation of the interface's member, which need not reach this one.</summary>
    public bool IsImplementedByEntity { get; init; }

    /// <summary>The Name template setting that names the member, e.g. <c>IdName</c>.</summary>
    public string NameSetting => InterfaceName + "Name";
}
