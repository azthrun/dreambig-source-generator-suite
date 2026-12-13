namespace DreamBig.Entities.Generator;

/// <summary>
/// The effective settings of one Entity: the type of each Member group's members as the generated code writes it, or
/// <see langword="null"/> when the Entity does not get the group, the name of each member, and how all of them are declared.
/// </summary>
/// <param name="IdType">The type of <c>Id</c>.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>; <c>UpdatedAt</c> is the nullable form of it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c> and <c>UpdatedBy</c>, already nullable.</param>
/// <param name="DeletionTimestampType">The type that <c>DeletedAt</c> is the nullable form of; set whenever the Entity has Soft delete.</param>
/// <param name="DeletionActorType">The type of <c>DeletedBy</c>, already nullable; set when the Entity has both Soft delete and Actor.</param>
/// <param name="ConcurrencyTokenType">The type of the Concurrency token, already nullable if it is a reference type.</param>
/// <param name="IdName">The name of the <c>Id</c> member, as the generated code writes it; the other names likewise.</param>
/// <param name="CreatedAtName">The name of the <c>CreatedAt</c> member.</param>
/// <param name="UpdatedAtName">The name of the <c>UpdatedAt</c> member.</param>
/// <param name="CreatedByName">The name of the <c>CreatedBy</c> member.</param>
/// <param name="UpdatedByName">The name of the <c>UpdatedBy</c> member.</param>
/// <param name="IsDeletedName">The name of the <c>IsDeleted</c> member.</param>
/// <param name="DeletedAtName">The name of the <c>DeletedAt</c> member.</param>
/// <param name="DeletedByName">The name of the <c>DeletedBy</c> member.</param>
/// <param name="ConcurrencyTokenName">The name of the Concurrency token member.</param>
/// <param name="Virtual">Whether the members are virtual; never on a sealed Entity, where C# does not allow it (CS0549).</param>
/// <param name="SetterAccess">Who can set the members; never <see cref="SetterAccess.Protected"/> on a sealed Entity, where it means the same as private and the compiler warns about it (CS0628).</param>
internal sealed record EntitySettings(
    string? IdType,
    string? TimestampType,
    string? ActorType,
    string? DeletionTimestampType,
    string? DeletionActorType,
    string? ConcurrencyTokenType,
    string IdName,
    string CreatedAtName,
    string UpdatedAtName,
    string CreatedByName,
    string UpdatedByName,
    string IsDeletedName,
    string DeletedAtName,
    string DeletedByName,
    string ConcurrencyTokenName,
    bool Virtual,
    SetterAccess SetterAccess)
{
    /// <summary>Takes each setting from the Entity, else from the Entity defaults, else the built-in default.</summary>
    /// <param name="target">The Entity, with the settings on its <c>[Entity]</c>.</param>
    /// <param name="defaults">The settings on <c>[assembly: EntityDefaults]</c>.</param>
    public static EntitySettings Resolve(EntityTarget target, DeclaredSettings defaults)
    {
        var entity = target.Settings;

        // Soft delete shares the types of Timestamps and Actor, but needs only Actor to be on, and only for DeletedBy.
        var timestampType = entity.TimestampType ?? defaults.TimestampType ?? "global::System.DateTimeOffset";
        var actorType = (entity.UseActor ?? defaults.UseActor ?? true) ? entity.ActorType ?? defaults.ActorType ?? "string?" : null;
        var useSoftDelete = entity.UseSoftDelete ?? defaults.UseSoftDelete ?? false;
        var setterAccess = entity.SetterAccess ?? defaults.SetterAccess ?? SetterAccess.Public;
        return new(
            (entity.UseId ?? defaults.UseId ?? true) ? entity.IdType ?? defaults.IdType ?? "global::System.Guid" : null,
            (entity.UseTimestamps ?? defaults.UseTimestamps ?? true) ? timestampType : null,
            actorType,
            useSoftDelete ? timestampType : null,
            useSoftDelete ? actorType : null,
            (entity.UseConcurrencyToken ?? defaults.UseConcurrencyToken ?? false) ? entity.ConcurrencyTokenType ?? defaults.ConcurrencyTokenType ?? "byte[]?" : null,
            Name(DeclaredSettings.IdNameSetting, "Id"),
            Name(DeclaredSettings.CreatedAtNameSetting, "CreatedAt"),
            Name(DeclaredSettings.UpdatedAtNameSetting, "UpdatedAt"),
            Name(DeclaredSettings.CreatedByNameSetting, "CreatedBy"),
            Name(DeclaredSettings.UpdatedByNameSetting, "UpdatedBy"),
            Name(DeclaredSettings.IsDeletedNameSetting, "IsDeleted"),
            Name(DeclaredSettings.DeletedAtNameSetting, "DeletedAt"),
            Name(DeclaredSettings.DeletedByNameSetting, "DeletedBy"),
            Name(DeclaredSettings.ConcurrencyTokenNameSetting, "RowVersion"),
            !target.IsSealed && (entity.Virtual ?? defaults.Virtual ?? false),
            target.IsSealed && setterAccess == SetterAccess.Protected ? SetterAccess.Private : setterAccess);

        string Name(string setting, string builtIn) =>
            NameTemplate.Expand(entity.NamePattern(setting) ?? defaults.NamePattern(setting) ?? builtIn, target.Name);
    }
}
