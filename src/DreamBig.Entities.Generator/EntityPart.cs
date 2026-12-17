using System.Collections.Immutable;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for what one Entity gets once its settings, the Entity defaults and the members it already has are
/// put together. It leaves out the locations of members that do not matter, so an edit that only moves the Entity does
/// not generate its part again.
/// </summary>
/// <param name="Namespace">See <see cref="EntityTarget"/>; likewise the next three.</param>
/// <param name="ContainingTypes">The containing types.</param>
/// <param name="Declaration">The Entity's own declaration.</param>
/// <param name="HintName">The generated file name.</param>
/// <param name="IsGenerated">Whether the part is generated: not when the generator gives up on the Entity, or a type from its settings is one its members cannot have.</param>
/// <param name="Virtual">Whether the generated members are virtual.</param>
/// <param name="SetterAccess">Who can set the generated members. Neither this nor <paramref name="Virtual"/> changes a member the Entity already has.</param>
/// <param name="Groups">The Member groups the Entity gets.</param>
/// <param name="IdEquality">The Id equality the Entity gets, or <see langword="null"/>.</param>
/// <param name="UnseenTypes">What the Entity names a type for that does not exist for the generator, and that <see cref="UnseenTypeAnalyzer"/> looks at again.</param>
/// <param name="Problems">What to report on the Entity.</param>
internal sealed record EntityPart(
    string? Namespace,
    EquatableArray<TypeDeclaration> ContainingTypes,
    TypeDeclaration Declaration,
    string HintName,
    bool IsGenerated,
    bool Virtual,
    SetterAccess SetterAccess,
    EquatableArray<MemberGroup> Groups,
    IdEquality? IdEquality,
    EquatableArray<UnseenType> UnseenTypes,
    EquatableArray<EntityProblem> Problems)
{
    public static EntityPart Resolve(EntityTarget target, EntityDefaults defaults)
    {
        // The Entity relies on the Entity defaults for a setting that is invalid there, which is already reported there.
        // As with an invalid setting on [Entity], nothing is generated even if the setting's Member group is off.
        if (!target.Problems.IsEmpty || defaults.Problems.Any(invalid => !target.Settings.Sets(invalid.Setting)))
        {
            return CreateEmpty(target.Problems);
        }

        var inherited = InheritedGroups.From(target.Bases, defaults.Settings);
        var settings = EntitySettings.Resolve(target.Name, target.IsSealed, target.Settings, defaults.Settings, inherited.Settings);
        var groups = ImmutableArray.CreateBuilder<MemberGroup>();
        var kept = new List<string>();
        var unseen = ImmutableArray.CreateBuilder<UnseenType>();
        var problems = ImmutableArray.CreateBuilder<EntityProblem>();
        problems.AddRange(inherited.FindProblems(target));
        foreach (var generatedGroup in MemberGroup.From(settings).Where(group => !inherited.Contains(group)))
        {
            var group = target.FindListed(generatedGroup.Key) is { } listed ? generatedGroup.WithNullabilityOf(listed.TypeArgument) : generatedGroup;

            // A member the Entity already has is kept. One that cannot take the place of the group's own costs the group
            // its interface, but not its other members, so the Consumer's code that uses those does not get errors too.
            var members = ImmutableArray.CreateBuilder<MemberSpec>();
            var implementsInterface = true;
            foreach (var member in group.Members)
            {
                var name = member.Name.TrimStart('@');
                var existing = target.ConsumerMembers.FirstOrDefault(candidate => candidate.Name == name) ?? inherited.FindMember(name);
                if (target.ImplementedMembers.Contains($"{group.Key}.{member.InterfaceName}"))
                {
                    // The interface needs nothing from a member of this name, so any that the Entity has will do.
                    if (existing is null)
                    {
                        members.Add(member with { NeedsForwarder = false, IsImplementedByEntity = true });
                    }
                    else
                    {
                        Keep(existing);
                    }
                }
                else if (existing is null)
                {
                    // The interface needs a public set accessor and its own type, so any other setter or nullability needs
                    // a forwarder, as a renamed member does.
                    var ignoresNullability = member.Type != member.InterfaceType;
                    members.Add(member with
                    {
                        NeedsForwarder = member.NeedsForwarder || settings.SetterAccess != SetterAccess.Public || ignoresNullability,
                        IgnoresNullability = ignoresNullability,
                    });
                }
                else if (existing.CanStandInFor(member))
                {
                    Keep(existing);
                    members.Add(existing.StandInFor(member));
                }
                else
                {
                    implementsInterface = false;

                    // When the setting for the generated member's type names the same missing type, that member has only a
                    // fallback type, and the setting is what gets reported. One that names another type missing here does
                    // not excuse the member, since another generator can emit that type.
                    var missingInSetting = group.TypeSettingOf(member) is { } setting ? inherited.MissingTypesOf(target, setting) : null;
                    var isSameMissingType = existing.MissingTypes is { } missing && missing == missingInSetting;
                    if (existing.Use != ConsumerMemberUse.Unknown && !isSameMissingType)
                    {
                        problems.Add(CannotStandIn(target, existing, member));
                    }
                    else if (missingInSetting is null)
                    {
                        // Without the interface, the Entity does not get Id equality either.
                        var losesEquality = group.Interface == MemberGroup.Identity && settings.UseIdEquality;
                        unseen.Add(losesEquality
                            ? new(UnseenTypeOwner.Member, existing.Name, member.Type)
                            : new(UnseenTypeOwner.Member, existing.Name, member.Type, group.ComparisonKey, group.RenamedMembers));
                    }
                }
            }

            groups.Add(group with { Members = new(members.ToImmutable()), ImplementsInterface = implementsInterface });
        }

        // One that a base Entity decides is reported there.
        unseen.AddRange(groups
            .GroupBy(group => group.TypeSetting)
            .Where(sameType => inherited.TypeOwnerOf(sameType.Key) is null && inherited.MissingTypesOf(target, sameType.Key) is not null)
            .Select(sameType => new UnseenType(UnseenTypeOwner.Setting, sameType.Key, sameType.First().Type.Name)));

        // The compiler reports an error on the setting, and would repeat it at every use in the generated code.
        if (!target.IsInObsoleteCode && groups.Any(group => group.UsesType && IsReportedAsError(group.Type)))
        {
            return CreateEmpty(problems: default);
        }

        var idEquality = IdEquality.Resolve(target, settings, groups.FirstOrDefault(group => group.Interface == MemberGroup.Identity), problems);
        if (kept.Count > 0)
        {
            problems.Insert(0, new(Diagnostics.MembersAlreadyDeclared, target.Location, target.DisplayName, string.Join(", ", kept.Select(name => $"'{name}'"))));
        }

        var unusable = FindInaccessibleTypes(target, inherited, groups).Concat(FindUnusableNames(target, groups, idEquality)).ToList();
        problems.AddRange(unusable);
        return unusable.Count > 0
            ? CreateEmpty(new(problems.ToImmutable()))
            : Create(settings, new(groups.ToImmutable()), idEquality, new(unseen.ToImmutable()), new(problems.ToImmutable()));

        // The type can come from an obsolete base Entity, where the compiler reports no error, while another place in the
        // project names the same type, on any setting, and gets the error there. So every place counts, not only the one that
        // decides.
        bool IsReportedAsError(SettingType type) =>
            target.Bases.Select(entity => entity.Settings).Concat([target.Settings, defaults.Settings])
                .Any(declared => declared.ReportsAsError(type));

        void Keep(ConsumerMember existing)
        {
            if (!existing.IsFromBaseEntity)
            {
                kept.Add(existing.Name);
            }
        }

        EntityPart CreateEmpty(EquatableArray<EntityProblem> problems) =>
            Create(settings: null, groups: default, idEquality: null, unseenTypes: default, problems);

        EntityPart Create(EntitySettings? settings, EquatableArray<MemberGroup> groups, IdEquality? idEquality, EquatableArray<UnseenType> unseenTypes, EquatableArray<EntityProblem> problems) =>
            new(target.Namespace, target.ContainingTypes, target.Declaration, target.HintName, settings is not null, settings?.Virtual ?? false, settings?.SetterAccess ?? SetterAccess.Public, groups, idEquality, unseenTypes, problems);
    }

    /// <summary>
    /// The types from the settings that generated members of this Entity cannot have, although those of another Entity
    /// might: file-local ones, and those less accessible than the Entity. One problem for each setting.
    /// </summary>
    private static IEnumerable<EntityProblem> FindInaccessibleTypes(EntityTarget target, InheritedGroups inherited, IEnumerable<MemberGroup> groups)
    {
        // The generated members are always public. A class may implement an interface with a less accessible type, so a
        // group that has only its interface left to generate is no problem.
        foreach (var group in groups.Where(group => group.Members.Any(member => member.IsGenerated)).GroupBy(group => group.TypeSetting).Select(sameType => sameType.First()))
        {
            var (setting, type) = (group.TypeSetting, group.Type);
            if (FindAccessReason(type) is not { } reason)
            {
                continue;
            }

            // The Entity can repeat the type that a base Entity decides, but cannot use another.
            var isOwn = target.Settings.TypeOf(setting)?.ComparisonKey == type.ComparisonKey;
            var location = isOwn ? target.LocationOf(setting) : target.Location;
            yield return inherited.TypeOwnerOf(setting) is { } owner
                ? new(Diagnostics.InaccessibleInheritedMemberType, location, target.DisplayName, setting, type.DisplayName, reason, owner.DisplayName)
                : new(isOwn ? Diagnostics.InaccessibleMemberType : Diagnostics.InaccessibleDefaultMemberType, location, target.DisplayName, setting, type.DisplayName, reason);
        }

        string? FindAccessReason(SettingType type) =>
            type.IsFileLocal ? "it is file-local; remove the file modifier and make it at least as accessible as the Entity"
            : type.AccessLimits.Any(limit => !target.AccessScopes.Any(scope => scope.IsWithin(limit))) ? "it is less accessible than the Entity; make it at least as accessible"
            : null;
    }

    /// <summary>
    /// The generated members with a name that is a valid identifier but one this Entity cannot give them or their
    /// accessors, one problem for each. Two members of one name are one problem, on the later one, as are more on each
    /// after the first. A member the Entity already has is not generated, so its name is no problem here.
    /// </summary>
    private static IEnumerable<EntityProblem> FindUnusableNames(EntityTarget target, IEnumerable<MemberGroup> groups, IdEquality? idEquality)
    {
        // In the order they are emitted.
        var generated = groups.SelectMany(group => group.Members).Where(member => member.IsGenerated).ToList();
        var names = generated.Select(member => member.Name.TrimStart('@')).ToList();
        for (var i = 0; i < names.Count; i++)
        {
            var (member, name) = (generated[i], names[i]);
            var first = names.IndexOf(name);
            var earlier = first < i ? generated[first] : null;
            var accessorOf = names.FirstOrDefault(other => name == "get_" + other || name == "set_" + other);
            var reason = name == target.Name ? "it is the Entity's own name"
                : target.TypeParameters.Contains(name) ? "it is the name of a type parameter of the Entity"
                : target.IsRecord && name == "Clone" ? "a record cannot have a member of that name"
                : idEquality is not null && IdEquality.IsOperatorName(name) ? "it is the name of an operator of Id equality"
                : earlier is not null ? null
                : accessorOf is not null ? $"it is the name of an accessor of the generated member '{accessorOf}'"
                : target.OwnAccessors.FirstOrDefault(accessor => accessor.Name == name) is { } own ? $"it is the name of an accessor of the Entity's member '{own.Member}'"
                : FindBlockedAccessor("get_" + name, parameterTypeKey: null) ?? FindBlockedAccessor("set_" + name, member.TypeKey);
            if (reason is not null)
            {
                yield return new(Diagnostics.UnusableMemberName, target.LocationOf(member.NameSetting), target.DisplayName, name, member.NameSetting, reason);
            }
            else if (earlier is not null)
            {
                // On the later member's Name template if the Entity sets it, else on the earlier one's.
                var location = target.LocationOf(target.Settings.Sets(member.NameSetting) ? member.NameSetting : earlier.NameSetting);
                yield return new(Diagnostics.UnusableMemberName, location, target.DisplayName, name, $"{earlier.NameSetting} and {member.NameSetting}", "two members cannot have one name");
            }
        }

        string? FindBlockedAccessor(string accessor, string? parameterTypeKey) =>
            accessor == target.Name ? $"its accessor '{accessor}' would have the Entity's own name"
            : target.TypeParameters.Contains(accessor) ? $"its accessor '{accessor}' would have the name of a type parameter of the Entity"
            : target.AccessorNamedMembers.Any(member => member.Blocks(accessor, parameterTypeKey)) ? $"its accessor '{accessor}' would have the name of a member of the Entity"
            : null;
    }

    private static EntityProblem CannotStandIn(EntityTarget target, ConsumerMember existing, MemberSpec member)
    {
        var location = existing.Location ?? target.Location;
        return existing.Type is { } type && !existing.HasTypeOf(member)
            ? new(Diagnostics.MemberHasAnotherType, location, target.DisplayName, existing.Name, TypeNames.ForMessage(type), TypeNames.ForMessage(member.Type))
            : new(Diagnostics.MemberCannotBeSet, location, target.DisplayName, existing.Name);
    }
}
