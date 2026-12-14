namespace DreamBig.Entities.Generator;

/// <summary>
/// The effective settings of one Entity: the type of each Member group's members as the generated code writes it, or
/// <see langword="null"/> when the Entity does not have the group, the name of each member, and how all of them are
/// declared. They include the groups it inherits from a base Entity.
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
/// <param name="UseIdEquality">Whether the Entity has Id equality, as the root of its hierarchy sets it; the Entity may still turn out unable to have it.</param>
/// <param name="Virtual">Whether the members are virtual; never on a sealed Entity, where C# does not allow it (CS0549).</param>
/// <param name="SetterAccess">Who can set the members; never <see cref="SetterAccess.Protected"/> on a sealed Entity, where it means the same as private and the compiler warns about it (CS0628).</param>
internal sealed record EntitySettings(
    SettingType? IdType,
    SettingType? TimestampType,
    SettingType? ActorType,
    SettingType? DeletionTimestampType,
    SettingType? DeletionActorType,
    SettingType? ConcurrencyTokenType,
    string IdName,
    string CreatedAtName,
    string UpdatedAtName,
    string CreatedByName,
    string UpdatedByName,
    string IsDeletedName,
    string DeletedAtName,
    string DeletedByName,
    string ConcurrencyTokenName,
    bool UseIdEquality,
    bool Virtual,
    SetterAccess SetterAccess)
{
    private static readonly SettingType DefaultIdType = new("global::System.Guid", "System.Guid", "global::System.Guid", "System.Guid");
    private static readonly SettingType DefaultTimestampType = new("global::System.DateTimeOffset", "System.DateTimeOffset", "global::System.DateTimeOffset", "System.DateTimeOffset");
    private static readonly SettingType DefaultActorType = new("string?", "System.String", "string", "string");
    private static readonly SettingType DefaultConcurrencyTokenType = new("byte[]?", "System.Byte[]", "byte[]", "byte[]");

    /// <summary>
    /// Takes each setting from the Entity, else from the Entity defaults, else the built-in default. A Member group the
    /// base Entity has stays as it is there, whatever the Entity sets, and so does Id equality, whether on or off.
    /// </summary>
    /// <param name="name">The Entity's name, for the Name templates.</param>
    /// <param name="isSealed">Whether the Entity is sealed.</param>
    /// <param name="entity">The settings on its <c>[Entity]</c>.</param>
    /// <param name="defaults">The settings on <c>[assembly: EntityDefaults]</c>.</param>
    /// <param name="inherited">The effective settings of the nearest base Entity, or <see langword="null"/> when there is none.</param>
    public static EntitySettings Resolve(string name, bool isSealed, DeclaredSettings entity, DeclaredSettings defaults, EntitySettings? inherited)
    {
        // Soft delete shares the types of Timestamps and Actor, but needs only Actor to be on, and only for DeletedBy.
        var timestampType = inherited?.TimestampType ?? inherited?.DeletionTimestampType ?? entity.TimestampType ?? defaults.TimestampType ?? DefaultTimestampType;
        var actorType = inherited?.ActorType ?? ((entity.UseActor ?? defaults.UseActor ?? true) ? entity.ActorType ?? defaults.ActorType ?? DefaultActorType : null);
        var useSoftDelete = inherited?.DeletionTimestampType is not null || (entity.UseSoftDelete ?? defaults.UseSoftDelete ?? false);
        var setterAccess = entity.SetterAccess ?? defaults.SetterAccess ?? SetterAccess.Public;
        return new(
            inherited?.IdType ?? ((entity.UseId ?? defaults.UseId ?? true) ? entity.IdType ?? defaults.IdType ?? DefaultIdType : null),
            inherited?.TimestampType is not null || (entity.UseTimestamps ?? defaults.UseTimestamps ?? true) ? timestampType : null,
            actorType,
            useSoftDelete ? timestampType : null,
            useSoftDelete ? actorType : null,
            inherited?.ConcurrencyTokenType ?? ((entity.UseConcurrencyToken ?? defaults.UseConcurrencyToken ?? false) ? entity.ConcurrencyTokenType ?? defaults.ConcurrencyTokenType ?? DefaultConcurrencyTokenType : null),
            Name(DeclaredSettings.IdNameSetting, "Id", inherited?.IdType is null ? null : inherited.IdName),
            Name(DeclaredSettings.CreatedAtNameSetting, "CreatedAt", inherited?.TimestampType is null ? null : inherited.CreatedAtName),
            Name(DeclaredSettings.UpdatedAtNameSetting, "UpdatedAt", inherited?.TimestampType is null ? null : inherited.UpdatedAtName),
            Name(DeclaredSettings.CreatedByNameSetting, "CreatedBy", inherited?.ActorType is null ? null : inherited.CreatedByName),
            Name(DeclaredSettings.UpdatedByNameSetting, "UpdatedBy", inherited?.ActorType is null ? null : inherited.UpdatedByName),
            Name(DeclaredSettings.IsDeletedNameSetting, "IsDeleted", inherited?.DeletionTimestampType is null ? null : inherited.IsDeletedName),
            Name(DeclaredSettings.DeletedAtNameSetting, "DeletedAt", inherited?.DeletionTimestampType is null ? null : inherited.DeletedAtName),
            Name(DeclaredSettings.DeletedByNameSetting, "DeletedBy", inherited?.DeletionActorType is null ? null : inherited.DeletedByName),
            Name(DeclaredSettings.ConcurrencyTokenNameSetting, "RowVersion", inherited?.ConcurrencyTokenType is null ? null : inherited.ConcurrencyTokenName),
            inherited?.UseIdEquality ?? entity.UseIdEquality ?? defaults.UseIdEquality ?? false,
            !isSealed && (entity.Virtual ?? defaults.Virtual ?? false),
            isSealed && setterAccess == SetterAccess.Protected ? SetterAccess.Private : setterAccess);

        string Name(string setting, string builtIn, string? inheritedName) =>
            inheritedName ?? NameTemplate.Expand(entity.NamePattern(setting) ?? defaults.NamePattern(setting) ?? builtIn, name);
    }
}
