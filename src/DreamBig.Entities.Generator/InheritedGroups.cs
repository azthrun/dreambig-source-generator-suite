namespace DreamBig.Entities.Generator;

/// <summary>
/// The Member groups an Entity inherits from its base Entities, which it therefore does not get itself. Not a pipeline
/// model: the step that decides what an Entity gets works it out from the models.
/// </summary>
internal sealed class InheritedGroups
{
    private readonly DeclaredSettings _defaults;

    /// <summary>Each group's interface with the base Entity that has the group's members, the root of the hierarchy first.</summary>
    private readonly List<(string Interface, BaseEntity Owner)> _groups = [];

    /// <summary>The members generated for the base Entities in the same project.</summary>
    private readonly List<ConsumerMember> _members = [];

    private InheritedGroups(DeclaredSettings defaults) => _defaults = defaults;

    /// <summary>The effective settings of the nearest base Entity, or <see langword="null"/> when there is none.</summary>
    public EntitySettings? Settings { get; private set; }

    /// <param name="bases">The base Entities, the root of the hierarchy first.</param>
    /// <param name="defaults">The Entity defaults of the project being compiled.</param>
    public static InheritedGroups From(EquatableArray<BaseEntity> bases, DeclaredSettings defaults)
    {
        var inherited = new InheritedGroups(defaults);
        foreach (var entity in bases)
        {
            var settings = EntitySettings.Resolve(entity.Name, isSealed: false, entity.Settings, entity.AssemblyDefaults ?? defaults, inherited.Settings);
            foreach (var group in MemberGroup.From(settings).Where(group => !inherited.Contains(group)))
            {
                inherited._groups.Add((group.Interface, entity));

                // Those of a referenced assembly are among the members the derived Entity already has. In the same project,
                // a member that the derived Entity cannot access took the place of the generated one.
                if (entity.AssemblyDefaults is null)
                {
                    inherited._members.AddRange(group.Members
                        .Select(member => ConsumerMember.Generated(member, settings.SetterAccess))
                        .Where(member => !entity.InaccessibleMembers.Contains(member.Name)));
                }
            }

            inherited.Settings = settings;
        }

        return inherited;
    }

    public bool Contains(MemberGroup group) => OwnerOf(group.Interface) is not null;

    /// <summary>The member of the given name generated for a base Entity in the same project, or <see langword="null"/>.</summary>
    public ConsumerMember? FindMember(string name) => _members.FirstOrDefault(member => member.Name == name);

    /// <summary>
    /// The settings on the Entity's own <c>[Entity]</c> that the inherited groups do not allow: another type or name is
    /// an error, switching a group off a warning, and so is another choice on Id equality than the root's. The Entity
    /// defaults are no problem; they only do not reach these groups.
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
            OtherIdEqualityThanRoot(),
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
                ? new(Diagnostics.OptOutHasNoEffect, target.LocationOf(setting), target.DisplayName, setting, owner.DisplayName)
                : null;

        // A record cannot have Id equality at all, which is reported instead.
        EntityProblem? OtherIdEqualityThanRoot() =>
            own.UseIdEquality is { } use && use != inherited.UseIdEquality && !target.IsRecord
                ? new(Diagnostics.IdEqualityHasNoEffect, target.LocationOf(DeclaredSettings.UseIdEqualitySetting), target.DisplayName, use ? "true" : "false", target.Bases.First().DisplayName)
                : null;

        EntityProblem? Type(string setting, SettingType? type, SettingType? inheritedType, params string[] groups) =>
            type is not null && inheritedType is not null && type.ComparisonKey != inheritedType.ComparisonKey
                ? Conflict(setting, TypeNames.ForMessage(type.Name), TypeNames.ForMessage(inheritedType.Name), groups)
                : null;

        EntityProblem? Name(string setting, string inheritedName, string group) =>
            own.NamePattern(setting) is { } pattern && NameTemplate.Expand(pattern, target.Name) is var name && name != inheritedName
                ? Conflict(setting, name.TrimStart('@'), inheritedName.TrimStart('@'), group)
                : null;

        // A base Entity's value that is itself an error, or the compiler's, gives nothing to conflict with.
        EntityProblem? Conflict(string setting, string given, string existing, params string[] groups) =>
            OwnerOf(groups) is { } owner && FindUnusable(owner, setting) is null
                ? new(Diagnostics.ConflictsWithBaseEntity, target.LocationOf(setting), target.DisplayName, setting, given, owner.DisplayName, existing)
                : null;
    }

    /// <summary>
    /// The missing types in the setting that decides the type of a member the Entity gets, whose type is then only a
    /// fallback; <see langword="null"/> when there are none. A base Entity decides the types it shares with a group that
    /// only the Entity has.
    /// </summary>
    /// <param name="target">The Entity.</param>
    /// <param name="setting">The setting, from <see cref="MemberGroup.TypeSettingOf"/>.</param>
    public string? MissingTypesOf(EntityTarget target, string setting)
    {
        var owner = TypeOwnerOf(setting);
        return (owner is null ? FindUnusable(target.Settings, _defaults, setting) : FindUnusable(owner, setting))?.MissingTypes;
    }

    /// <summary>
    /// The base Entity that decides the type a setting gives to the members the Entity gets, or <see langword="null"/>
    /// when the Entity's own setting or the Entity defaults do.
    /// </summary>
    public BaseEntity? TypeOwnerOf(string setting) => setting switch
    {
        DeclaredSettings.TimestampTypeSetting => OwnerOf(MemberGroup.Timestamps, MemberGroup.SoftDelete),
        DeclaredSettings.ActorTypeSetting => OwnerOf(MemberGroup.Actor),

        // Only one group has the type, and the Entity would not get that group if a base Entity had it.
        _ => null,
    };

    /// <summary>The base Entity that has the first of the given groups in the hierarchy, or <see langword="null"/> when none has one.</summary>
    private BaseEntity? OwnerOf(params string[] interfaces) => _groups.FirstOrDefault(group => interfaces.Contains(group.Interface)).Owner;

    /// <summary>The base Entity's value for the setting, its own or from the Entity defaults it has, if it counts as not set.</summary>
    private UnusableSetting? FindUnusable(BaseEntity entity, string setting) => FindUnusable(entity.Settings, entity.AssemblyDefaults ?? _defaults, setting);

    private static UnusableSetting? FindUnusable(DeclaredSettings own, DeclaredSettings defaults, string setting) =>
        own.Unusable.Concat(own.Sets(setting) ? [] : defaults.Unusable).FirstOrDefault(unusable => unusable.Setting == setting);
}
