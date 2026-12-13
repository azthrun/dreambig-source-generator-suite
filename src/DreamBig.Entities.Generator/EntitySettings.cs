namespace DreamBig.Entities.Generator;

/// <summary>
/// The effective settings of one Entity: the type of each Member group's members as the generated code writes it, or
/// <see langword="null"/> when the Entity does not get the group.
/// </summary>
/// <param name="IdType">The type of <c>Id</c>.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>; <c>UpdatedAt</c> is the nullable form of it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c> and <c>UpdatedBy</c>, already nullable.</param>
internal sealed record EntitySettings(string? IdType, string? TimestampType, string? ActorType)
{
    /// <summary>Takes each setting from the Entity, else from the Entity defaults, else the built-in default.</summary>
    public static EntitySettings Resolve(DeclaredSettings entity, DeclaredSettings defaults) => new(
        (entity.UseId ?? defaults.UseId ?? true) ? entity.IdType ?? defaults.IdType ?? "global::System.Guid" : null,
        (entity.UseTimestamps ?? defaults.UseTimestamps ?? true) ? entity.TimestampType ?? defaults.TimestampType ?? "global::System.DateTimeOffset" : null,
        (entity.UseActor ?? defaults.UseActor ?? true) ? entity.ActorType ?? defaults.ActorType ?? "string?" : null);
}
