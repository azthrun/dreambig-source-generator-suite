namespace DreamBig.Entities.Generator;

/// <summary>
/// The effective settings of one Entity: the type of each Member group's members as the generated code writes it, or
/// <see langword="null"/> when the Entity does not get the group, and the name of each member.
/// </summary>
/// <param name="IdType">The type of <c>Id</c>.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>; <c>UpdatedAt</c> is the nullable form of it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c> and <c>UpdatedBy</c>, already nullable.</param>
/// <param name="IdName">The name of the <c>Id</c> member, as the generated code writes it; the other names likewise.</param>
/// <param name="CreatedAtName">The name of the <c>CreatedAt</c> member.</param>
/// <param name="UpdatedAtName">The name of the <c>UpdatedAt</c> member.</param>
/// <param name="CreatedByName">The name of the <c>CreatedBy</c> member.</param>
/// <param name="UpdatedByName">The name of the <c>UpdatedBy</c> member.</param>
internal sealed record EntitySettings(
    string? IdType,
    string? TimestampType,
    string? ActorType,
    string IdName,
    string CreatedAtName,
    string UpdatedAtName,
    string CreatedByName,
    string UpdatedByName)
{
    /// <summary>Takes each setting from the Entity, else from the Entity defaults, else the built-in default.</summary>
    /// <param name="entityName">The Entity's own name, which <c>{Entity}</c> in a Name template stands for.</param>
    /// <param name="entity">The settings on <c>[Entity]</c>.</param>
    /// <param name="defaults">The settings on <c>[assembly: EntityDefaults]</c>.</param>
    public static EntitySettings Resolve(string entityName, DeclaredSettings entity, DeclaredSettings defaults)
    {
        return new(
            (entity.UseId ?? defaults.UseId ?? true) ? entity.IdType ?? defaults.IdType ?? "global::System.Guid" : null,
            (entity.UseTimestamps ?? defaults.UseTimestamps ?? true) ? entity.TimestampType ?? defaults.TimestampType ?? "global::System.DateTimeOffset" : null,
            (entity.UseActor ?? defaults.UseActor ?? true) ? entity.ActorType ?? defaults.ActorType ?? "string?" : null,
            Name(DeclaredSettings.IdNameSetting, "Id"),
            Name(DeclaredSettings.CreatedAtNameSetting, "CreatedAt"),
            Name(DeclaredSettings.UpdatedAtNameSetting, "UpdatedAt"),
            Name(DeclaredSettings.CreatedByNameSetting, "CreatedBy"),
            Name(DeclaredSettings.UpdatedByNameSetting, "UpdatedBy"));

        string Name(string setting, string builtIn) =>
            NameTemplate.Expand(entity.NamePattern(setting) ?? defaults.NamePattern(setting) ?? builtIn, entityName);
    }
}
