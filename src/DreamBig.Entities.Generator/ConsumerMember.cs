using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// A member the Entity already has without the generator: its own, or one it inherits. Every one is kept, because the
/// names of the generated members also depend on the Entity defaults, which the step that reads the Entity does not know.
/// </summary>
/// <param name="Name">The member's name, without keyword escaping.</param>
/// <param name="Use">What the generated code can do with the member.</param>
/// <param name="Type">The type of a property or field, as the generated code writes it; <see langword="null"/> for any other member.</param>
/// <param name="NullableType">The nullable form of a reference type, or <see langword="null"/>.</param>
/// <param name="Location">The member's name in the Consumer's code, or <see langword="null"/> when it comes from a referenced assembly.</param>
internal sealed record ConsumerMember(string Name, ConsumerMemberUse Use, string? Type, string? NullableType, LocationInfo? Location)
{
    /// <summary>
    /// The members declared on the Entity and those it can access on its base classes, at most one per name: the one
    /// that the name means inside the Entity. A base class that is itself an Entity ends the search: what a derived
    /// Entity inherits from it is not a collision.
    /// </summary>
    public static EquatableArray<ConsumerMember> FindAll(INamedTypeSymbol entity, INamedTypeSymbol entityAttribute, Compilation compilation, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var members = ImmutableArray.CreateBuilder<ConsumerMember>();
        for (INamedTypeSymbol? type = entity; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isEntity = SymbolEqualityComparer.Default.Equals(type, entity);
            if (!isEntity && type.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, entityAttribute)))
            {
                break;
            }

            foreach (var member in type.GetMembers())
            {
                // Leaves out constructors, accessors and explicit interface implementations, which take up no name.
                if (member.CanBeReferencedByName && (isEntity || IsAccessible(member)) && names.Add(member.Name))
                {
                    members.Add(From(member));
                }
            }
        }

        return new(members.ToImmutable());

        bool IsAccessible(ISymbol member) => compilation.IsSymbolAccessibleWithin(member, entity, throughType: member.IsStatic ? null : entity);

        ConsumerMember From(ISymbol member)
        {
            var (type, use) = member switch
            {
                IPropertySymbol property => (property.Type, UseOf(property)),
                IFieldSymbol { IsConst: false, IsReadOnly: false, IsStatic: false } field => (field.Type, ConsumerMemberUse.ReadAndWrite),
                IFieldSymbol field => (field.Type, ConsumerMemberUse.None),
                _ => (null, ConsumerMemberUse.None),
            };
            if (type is not null && TypeNames.HasMissingType(type))
            {
                use = ConsumerMemberUse.Unknown;
            }

            var location = member.Locations.FirstOrDefault(candidate => candidate.IsInSource);
            return new(
                member.Name,
                use,
                type is null ? null : TypeNames.Display(type),
                type is { IsReferenceType: true } ? TypeNames.Nullable(type) : null,
                location is null ? null : LocationInfo.From(location));
        }

        ConsumerMemberUse UseOf(IPropertySymbol property)
        {
            // An override may declare only one of the accessors and inherit the other.
            var get = Accessor(property, static candidate => candidate.GetMethod);
            var set = Accessor(property, static candidate => candidate.SetMethod);
            if (property.IsStatic || get is null || set is null || set.IsInitOnly || !IsAccessible(get) || !IsAccessible(set))
            {
                return ConsumerMemberUse.None;
            }

            return get.DeclaredAccessibility == Accessibility.Public && set.DeclaredAccessibility == Accessibility.Public
                ? ConsumerMemberUse.ImplementInterface
                : ConsumerMemberUse.ReadAndWrite;
        }
    }

    private static IMethodSymbol? Accessor(IPropertySymbol property, Func<IPropertySymbol, IMethodSymbol?> accessor)
    {
        for (var candidate = property; candidate is not null; candidate = candidate.OverriddenProperty)
        {
            if (accessor(candidate) is { } method)
            {
                return method;
            }
        }

        return null;
    }
}

/// <summary>What the generated code can do with a member the Entity already has.</summary>
internal enum ConsumerMemberUse
{
    /// <summary>Nothing: it is not an instance property or field the Entity can both read and set.</summary>
    None,

    /// <summary>Not known, because its type does not exist. The compiler reports that, so the generator does not report the member too.</summary>
    Unknown,

    /// <summary>Read and set it from inside the Entity, so an explicit interface implementation can forward to it.</summary>
    ReadAndWrite,

    /// <summary>As <see cref="ReadAndWrite"/>, and as a public property it also implements an interface member of its name and type.</summary>
    ImplementInterface,
}
