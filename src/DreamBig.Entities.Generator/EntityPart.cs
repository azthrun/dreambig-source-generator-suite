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
/// <param name="Groups">The Member groups the Entity gets, or <see langword="null"/> when the generator gives up on the Entity.</param>
/// <param name="Problems">What to report on the Entity.</param>
internal sealed record EntityPart(
    string? Namespace,
    EquatableArray<TypeDeclaration> ContainingTypes,
    TypeDeclaration Declaration,
    string HintName,
    EquatableArray<MemberGroup>? Groups,
    EquatableArray<EntityProblem> Problems)
{
    public static EntityPart Resolve(EntityTarget target, EntityDefaults defaults)
    {
        // The Entity relies on the Entity defaults for a setting that is invalid there, which is already reported there.
        // As with an invalid setting on [Entity], nothing is generated even if the setting's Member group is off.
        if (!target.Problems.IsEmpty || defaults.Problems.Any(invalid => !target.Settings.Sets(invalid.Setting)))
        {
            return Create(groups: null, target.Problems);
        }

        var settings = EntitySettings.Resolve(target.Name, target.Settings, defaults.Settings);
        var problems = ImmutableArray.CreateBuilder<EntityProblem>();
        var skipped = new List<string>();
        var groups = EntitySource.Groups(settings).Select(group => Fit(target, group, skipped, problems)).ToImmutableArray();
        if (skipped.Count > 0)
        {
            problems.Insert(0, new(Diagnostics.MembersAlreadyDeclared, target.Location, target.DisplayName, string.Join(", ", skipped.Select(name => $"'{name}'"))));
        }

        return Create(new(groups), new(problems.ToImmutable()));

        EntityPart Create(EquatableArray<MemberGroup>? groups, EquatableArray<EntityProblem> problems) =>
            new(target.Namespace, target.ContainingTypes, target.Declaration, target.HintName, groups, problems);
    }

    /// <summary>
    /// Fits a Member group to the members the Entity already has: one of the right type takes the place of the group's
    /// own, and one that cannot is a problem and costs the group its interface. The group's other members are generated
    /// either way, so the Consumer's code that uses them does not get errors too.
    /// </summary>
    private static MemberGroup Fit(EntityTarget target, MemberGroup group, List<string> skipped, ImmutableArray<EntityProblem>.Builder problems)
    {
        var implementsInterface = true;
        var members = ImmutableArray.CreateBuilder<MemberSpec>();
        foreach (var member in group.Members)
        {
            var name = member.Name.TrimStart('@');
            if (target.ConsumerMembers.FirstOrDefault(candidate => candidate.Name == name) is not { } existing)
            {
                members.Add(member);
                continue;
            }

            var sameType = existing.Type == member.Type || existing.NullableType == member.Type;
            if (existing.Use == ConsumerMemberUse.Unknown || !sameType || existing.Use == ConsumerMemberUse.None)
            {
                implementsInterface = false;
                if (existing.Use != ConsumerMemberUse.Unknown)
                {
                    var location = existing.Location ?? target.Location;
                    problems.Add(existing.Type is { } type && !sameType
                        ? new(Diagnostics.MemberHasAnotherType, location, target.DisplayName, name, ForMessage(type), ForMessage(member.Type))
                        : new(Diagnostics.MemberCannotBeSet, location, target.DisplayName, name));
                }
            }
            else
            {
                skipped.Add(name);
            }

            members.Add(member with
            {
                IsGenerated = false,
                NeedsForwarder = member.NeedsForwarder || existing.Use != ConsumerMemberUse.ImplementInterface || existing.Type != member.Type,
                IgnoresNullability = existing.Type != member.Type,
            });
        }

        return group with { Members = new(members.ToImmutable()), ImplementsInterface = implementsInterface };
    }

    private static string ForMessage(string type) => type.Replace("global::", string.Empty);
}
