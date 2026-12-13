namespace DreamBig.Entities.Generator;

/// <summary>A Member group: the interface that exposes it, as implemented by the Entity, and its members.</summary>
/// <param name="Interface">The interface's name, <c>global::</c>-qualified, without type parameters.</param>
/// <param name="TypeParameter">The interface's type parameter, for the <c>cref</c> in each member's docs.</param>
/// <param name="TypeArgument">The type argument the Entity implements the interface with, <c>global::</c>-qualified.</param>
/// <param name="Members">The group's members, in the order they are emitted.</param>
internal sealed record MemberGroup(string Interface, string TypeParameter, string TypeArgument, EquatableArray<MemberSpec> Members)
{
    // The interface of each group, which also identifies the group.
    public const string Identity = "global::DreamBig.Entities.IHasId";
    public const string Timestamps = "global::DreamBig.Entities.ITimestamped";
    public const string Actor = "global::DreamBig.Entities.IActorStamped";
    public const string SoftDelete = "global::DreamBig.Entities.ISoftDeletable";
    public const string DeletionActor = "global::DreamBig.Entities.IDeletionActorStamped";
    public const string ConcurrencyToken = "global::DreamBig.Entities.IHasConcurrencyToken";

    /// <summary>Whether the Entity implements the interface: not when a member it already has cannot stand in for the group's own.</summary>
    public bool ImplementsInterface { get; init; } = true;

    /// <summary>The interface with its type argument, e.g. <c>global::DreamBig.Entities.IHasId&lt;long&gt;</c>.</summary>
    public string ImplementedInterface => $"{Interface}<{TypeArgument}>";

    /// <summary>
    /// The Member groups the settings leave on, in the order they are emitted: each one's interface goes on the base
    /// list and its members into the body. Soft delete is two entries, since <c>DeletedBy</c> has an interface of its own.
    /// </summary>
    public static IEnumerable<MemberGroup> From(EntitySettings settings)
    {
        if (settings.IdType is { Name: var id })
        {
            yield return new(
                Identity,
                "TId",
                id,
                new([
                    new(
                        "Gets or sets the identifier of this Entity.",
                        "Your code or your database assigns it; DreamBig.Entities only declares it.",
                        id,
                        "Id",
                        settings.IdName),
                ]));
        }

        if (settings.TimestampType is { Name: var timestamp })
        {
            yield return new(
                Timestamps,
                "TTimestamp",
                timestamp,
                new([
                    new(
                        "Gets or sets when this Entity was created.",
                        "Set it when the Entity is first saved; DreamBig.Entities only declares it.",
                        timestamp,
                        "CreatedAt",
                        settings.CreatedAtName),
                    new(
                        "Gets or sets when this Entity was last updated, or <see langword=\"null\"/> if it never was.",
                        "Set it whenever the Entity is saved again; DreamBig.Entities only declares it.",
                        timestamp + "?",
                        "UpdatedAt",
                        settings.UpdatedAtName),
                ]));
        }

        if (settings.ActorType is { Name: var actor })
        {
            yield return new(
                Actor,
                "TActor",
                actor,
                new([
                    new(
                        "Gets or sets who created this Entity, or <see langword=\"null\"/> if that is not known.",
                        "Set it when the Entity is first saved; DreamBig.Entities only declares it.",
                        actor,
                        "CreatedBy",
                        settings.CreatedByName),
                    new(
                        "Gets or sets who last updated this Entity, or <see langword=\"null\"/> if that is not known.",
                        "Set it whenever the Entity is saved again; DreamBig.Entities only declares it.",
                        actor,
                        "UpdatedBy",
                        settings.UpdatedByName),
                ]));
        }

        if (settings.DeletionTimestampType is { Name: var deletionTimestamp })
        {
            yield return new(
                SoftDelete,
                "TTimestamp",
                deletionTimestamp,
                new([
                    new(
                        "Gets or sets whether this Entity is deleted.",
                        "Set it instead of removing the Entity; DreamBig.Entities only declares it.",
                        "bool",
                        "IsDeleted",
                        settings.IsDeletedName),
                    new(
                        "Gets or sets when this Entity was deleted, or <see langword=\"null\"/> if it is not deleted.",
                        "Set it when the Entity is marked as deleted; DreamBig.Entities only declares it.",
                        deletionTimestamp + "?",
                        "DeletedAt",
                        settings.DeletedAtName),
                ]));
        }

        if (settings.DeletionActorType is { Name: var deletionActor })
        {
            yield return new(
                DeletionActor,
                "TActor",
                deletionActor,
                new([
                    new(
                        "Gets or sets who deleted this Entity, or <see langword=\"null\"/> if it is not deleted or that is not known.",
                        "Set it when the Entity is marked as deleted; DreamBig.Entities only declares it.",
                        deletionActor,
                        "DeletedBy",
                        settings.DeletedByName),
                ]));
        }

        if (settings.ConcurrencyTokenType is { Name: var token })
        {
            yield return new(
                ConcurrencyToken,
                "TToken",
                token,
                new([
                    new(
                        "Gets or sets the Concurrency token of this Entity: a value that changes every time the Entity is saved, so that a save based on outdated data can be detected.",
                        "Your code or your database assigns it; DreamBig.Entities only declares it.",
                        token,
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
/// <param name="InterfaceName">The name of the interface's member that exposes it.</param>
/// <param name="Name">The member's name on the Entity, keywords escaped.</param>
internal sealed record MemberSpec(string Summary, string SetBy, string Type, string InterfaceName, string Name)
{
    /// <summary>Whether the generator declares the member: not when the Entity already has it.</summary>
    public bool IsGenerated { get; init; } = true;

    /// <summary>Whether the interface needs an explicit implementation to reach or set the member.</summary>
    public bool NeedsForwarder { get; init; } = Name != InterfaceName;

    /// <summary>Whether the member's type differs from <see cref="Type"/> in its nullable annotation, which the forwarder then has to ignore.</summary>
    public bool IgnoresNullability { get; init; }

    /// <summary>Whether the member is obsolete, which the forwarder then has to be too, so that using it gives no warning or error.</summary>
    public bool IsObsolete { get; init; }

    /// <summary>Whether the Entity itself has an explicit implementation of the interface's member, which need not reach this one.</summary>
    public bool IsImplementedByEntity { get; init; }
}
