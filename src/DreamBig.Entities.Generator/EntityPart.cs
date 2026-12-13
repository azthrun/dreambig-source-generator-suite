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
/// <param name="IsGenerated">Whether the part is generated: not when the generator gives up on the Entity.</param>
/// <param name="Groups">The Member groups the Entity gets.</param>
/// <param name="Problems">What to report on the Entity.</param>
internal sealed record EntityPart(
    string? Namespace,
    EquatableArray<TypeDeclaration> ContainingTypes,
    TypeDeclaration Declaration,
    string HintName,
    bool IsGenerated,
    EquatableArray<MemberGroup> Groups,
    EquatableArray<EntityProblem> Problems)
{
    public static EntityPart Resolve(EntityTarget target, EntityDefaults defaults)
    {
        // The Entity relies on the Entity defaults for a setting that is invalid there, which is already reported there.
        // As with an invalid setting on [Entity], nothing is generated even if the setting's Member group is off.
        if (!target.Problems.IsEmpty || defaults.Problems.Any(invalid => !target.Settings.Sets(invalid.Setting)))
        {
            return Create(isGenerated: false, groups: default, target.Problems);
        }

        var groups = ImmutableArray.CreateBuilder<MemberGroup>();
        var kept = new List<string>();
        var problems = ImmutableArray.CreateBuilder<EntityProblem>();
        foreach (var group in MemberGroup.From(EntitySettings.Resolve(target.Name, target.Settings, defaults.Settings)))
        {
            // A member the Entity already has is kept. One that cannot take the place of the group's own costs the group
            // its interface, but not its other members, so the Consumer's code that uses those does not get errors too.
            var members = ImmutableArray.CreateBuilder<MemberSpec>();
            var implementsInterface = true;
            foreach (var member in group.Members)
            {
                var name = member.Name.TrimStart('@');
                var existing = target.ConsumerMembers.FirstOrDefault(candidate => candidate.Name == name);
                if (target.ImplementedMembers.Contains($"{group.ImplementedInterface}.{member.InterfaceName}"))
                {
                    // The interface needs nothing from a member of this name, so any that the Entity has will do.
                    if (existing is null)
                    {
                        members.Add(member with { NeedsForwarder = false, IsImplementedByEntity = true });
                    }
                    else
                    {
                        kept.Add(name);
                    }
                }
                else if (existing is null)
                {
                    members.Add(member);
                }
                else if (existing.CanStandInFor(member))
                {
                    kept.Add(name);
                    members.Add(existing.StandInFor(member));
                }
                else
                {
                    implementsInterface = false;
                    if (existing.Use != ConsumerMemberUse.Unknown)
                    {
                        problems.Add(CannotStandIn(target, existing, member));
                    }
                }
            }

            groups.Add(group with { Members = new(members.ToImmutable()), ImplementsInterface = implementsInterface });
        }

        if (kept.Count > 0)
        {
            problems.Insert(0, new(Diagnostics.MembersAlreadyDeclared, target.Location, target.DisplayName, string.Join(", ", kept.Select(name => $"'{name}'"))));
        }

        return Create(isGenerated: true, new(groups.ToImmutable()), new(problems.ToImmutable()));

        EntityPart Create(bool isGenerated, EquatableArray<MemberGroup> groups, EquatableArray<EntityProblem> problems) =>
            new(target.Namespace, target.ContainingTypes, target.Declaration, target.HintName, isGenerated, groups, problems);
    }

    private static EntityProblem CannotStandIn(EntityTarget target, ConsumerMember existing, MemberSpec member)
    {
        var location = existing.Location ?? target.Location;
        return existing.Type is { } type && !existing.HasTypeOf(member)
            ? new(Diagnostics.MemberHasAnotherType, location, target.DisplayName, existing.Name, ForMessage(type), ForMessage(member.Type))
            : new(Diagnostics.MemberCannotBeSet, location, target.DisplayName, existing.Name);
    }

    private static string ForMessage(string type) => type.Replace("global::", string.Empty);
}
