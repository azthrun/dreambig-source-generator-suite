namespace DreamBig.Entities.Generator;

/// <summary>
/// The Member groups an Entity inherits from its base Entities, which it therefore does not get itself. Not a pipeline
/// model: the step that decides what an Entity gets works it out from the models.
/// </summary>
internal sealed class InheritedGroups
{
    private readonly EntityDefaults _defaults;

    /// <summary>Each group's interface with the base Entity that has the group's members, the root of the hierarchy first.</summary>
    private readonly List<(string Interface, BaseEntity Owner)> _groups = [];
    private readonly List<ConsumerMember> _members = [];

    private InheritedGroups(EntityDefaults defaults) => _defaults = defaults;

    /// <summary>The effective settings of the nearest base Entity, or <see langword="null"/> when there is none.</summary>
    public EntitySettings? Settings { get; private set; }

    /// <param name="bases">The base Entities, the root of the hierarchy first.</param>
    /// <param name="defaults">The Entity defaults of the project being compiled.</param>
    public static InheritedGroups From(EquatableArray<BaseEntity> bases, EntityDefaults defaults)
    {
        var inherited = new InheritedGroups(defaults);
        foreach (var entity in bases)
        {
            var settings = EntitySettings.Resolve(entity.Name, isSealed: false, entity.Settings, entity.AssemblyDefaults ?? defaults.Settings, inherited.Settings);
            foreach (var group in MemberGroup.From(settings).Where(group => !inherited.Contains(group)))
            {
                inherited._groups.Add((group.Interface, entity));
                inherited._members.AddRange(group.Members.Select(member => ConsumerMember.Generated(member, settings.SetterAccess)));
            }

            inherited.Settings = settings;
        }

        return inherited;
    }

    public bool Contains(MemberGroup group) => OwnerOf(group.Interface) is not null;

    /// <summary>The generated member of a base Entity with the given name, or <see langword="null"/>.</summary>
    public ConsumerMember? FindMember(string name) => _members.FirstOrDefault(member => member.Name == name);

    /// <summary>
    /// The settings on the Entity's own <c>[Entity]</c> that the inherited groups do not allow: another type or name is
    /// an error, switching a group off a warning. The Entity defaults are no problem; they only do not reach these groups.
    /// </summary>
    public IEnumerable<EntityProblem> FindProblems(EntityTarget target)
    {
        if (Settings is not { } inherited)
        {
            return [];
        }

        var own = target.Settings;
        return new[]
        {
            OptOut(DeclaredSettings.UseIdSetting, own.UseId, MemberGroup.Identity),
            OptOut(DeclaredSettings.UseTimestampsSetting, own.UseTimestamps, MemberGroup.Timestamps),
            OptOut(DeclaredSettings.UseActorSetting, own.UseActor, MemberGroup.Actor),
            OptOut(DeclaredSettings.UseSoftDeleteSetting, own.UseSoftDelete, MemberGroup.SoftDelete),
            OptOut(DeclaredSettings.UseConcurrencyTokenSetting, own.UseConcurrencyToken, MemberGroup.ConcurrencyToken),
            Type(DeclaredSettings.IdTypeSetting, own.IdType, inherited.IdType, MemberGroup.Identity),

            // Timestamps and Soft delete share this type, and either can be the one that is inherited.
            Type(DeclaredSettings.TimestampTypeSetting, own.TimestampType, inherited.TimestampType ?? inherited.DeletionTimestampType, MemberGroup.Timestamps, MemberGroup.SoftDelete),
            Type(DeclaredSettings.ActorTypeSetting, own.ActorType, inherited.ActorType, MemberGroup.Actor),
            Type(DeclaredSettings.ConcurrencyTokenTypeSetting, own.ConcurrencyTokenType, inherited.ConcurrencyTokenType, MemberGroup.ConcurrencyToken),
            Name(DeclaredSettings.IdNameSetting, inherited.IdName, MemberGroup.Identity),
            Name(DeclaredSettings.CreatedAtNameSetting, inherited.CreatedAtName, MemberGroup.Timestamps),
            Name(DeclaredSettings.UpdatedAtNameSetting, inherited.UpdatedAtName, MemberGroup.Timestamps),
            Name(DeclaredSettings.CreatedByNameSetting, inherited.CreatedByName, MemberGroup.Actor),
            Name(DeclaredSettings.UpdatedByNameSetting, inherited.UpdatedByName, MemberGroup.Actor),
            Name(DeclaredSettings.IsDeletedNameSetting, inherited.IsDeletedName, MemberGroup.SoftDelete),
            Name(DeclaredSettings.DeletedAtNameSetting, inherited.DeletedAtName, MemberGroup.SoftDelete),
            Name(DeclaredSettings.DeletedByNameSetting, inherited.DeletedByName, MemberGroup.DeletionActor),
            Name(DeclaredSettings.ConcurrencyTokenNameSetting, inherited.ConcurrencyTokenName, MemberGroup.ConcurrencyToken),
        }.OfType<EntityProblem>();

        EntityProblem? OptOut(string setting, bool? use, string group) =>
            use is false && OwnerOf(group) is { } owner
                ? new(Diagnostics.OptOutHasNoEffect, LocationOf(setting), target.DisplayName, setting, owner.DisplayName)
                : null;

        EntityProblem? Type(string setting, string? type, string? inheritedType, params string[] groups) =>
            type is not null && inheritedType is not null && !TypeNames.AreSame(type, inheritedType)
                ? Conflict(setting, TypeNames.ForMessage(type), TypeNames.ForMessage(inheritedType), groups)
                : null;

        EntityProblem? Name(string setting, string inheritedName, string group) =>
            own.NamePattern(setting) is { } pattern && NameTemplate.Expand(pattern, target.Name) is var name && name != inheritedName
                ? Conflict(setting, name.TrimStart('@'), inheritedName.TrimStart('@'), group)
                : null;

        // A base Entity's value that is itself an error is reported there, and gives nothing to conflict with.
        EntityProblem? Conflict(string setting, string given, string existing, params string[] groups) =>
            OwnerOf(groups) is { } owner && !HasInvalid(owner, setting)
                ? new(Diagnostics.ConflictsWithBaseEntity, LocationOf(setting), target.DisplayName, setting, given, owner.DisplayName, existing)
                : null;

        LocationInfo LocationOf(string setting) => target.SettingLocations.First(candidate => candidate.Setting == setting).Location;
    }

    /// <summary>The base Entity that has the first of the given groups in the hierarchy, or <see langword="null"/> when none has one.</summary>
    private BaseEntity? OwnerOf(params string[] interfaces) => _groups.FirstOrDefault(group => interfaces.Contains(group.Interface)).Owner;

    private bool HasInvalid(BaseEntity entity, string setting) =>
        entity.InvalidSettings.Contains(setting)
        || (entity.AssemblyDefaults is null && !entity.Settings.Sets(setting) && _defaults.Problems.Any(invalid => invalid.Setting == setting));
}
