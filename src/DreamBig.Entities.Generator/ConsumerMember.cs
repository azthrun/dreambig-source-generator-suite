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
/// <param name="MissingTypes">The types in <paramref name="Type"/> that do not exist, also when <paramref name="Use"/> is known; see <see cref="TypeNames.MissingTypes"/>.</param>
/// <param name="IsObsolete">Whether using the member, or an accessor of it, gives the Consumer's own warning or error that it is obsolete.</param>
/// <param name="IsFromBaseEntity">Whether the member is inherited through a base class that is itself an Entity, where taking the place of a generated member is no surprise to warn about.</param>
/// <param name="Location">The member's name in the Consumer's code, or <see langword="null"/> when it is generated or comes from a referenced assembly.</param>
internal sealed record ConsumerMember(string Name, ConsumerMemberUse Use, string? Type, string? NullableType, string? MissingTypes, bool IsObsolete, bool IsFromBaseEntity, LocationInfo? Location)
{
    /// <summary>The IDs under which the compiler reports a use of the member as experimental in the generated code; see <see cref="ObsoleteAttributes.FindExperimentalIds"/>.</summary>
    public EquatableArray<string> ExperimentalIds { get; init; }

    /// <summary>
    /// A member generated for a base Entity, as a derived Entity sees it. <see cref="FindAll"/> finds it only when the
    /// base Entity is in a referenced assembly.
    /// </summary>
    public static ConsumerMember Generated(MemberSpec member, SetterAccess setterAccess) => new(
        member.Name.TrimStart('@'),
        setterAccess switch
        {
            SetterAccess.Public => ConsumerMemberUse.ImplementInterface,
            SetterAccess.Protected => ConsumerMemberUse.ReadAndWrite,
            _ => ConsumerMemberUse.None,
        },
        member.Type,
        NullableType: null,
        MissingTypes: null,
        IsObsolete: false,
        IsFromBaseEntity: true,
        Location: null);

    /// <summary>Whether the type is that of the generated member; <c>string</c> and <c>string?</c> are one type to C#.</summary>
    public bool HasTypeOf(MemberSpec member) => IsSameType(Type, NullableType, member.Type);

    /// <summary>As <see cref="HasTypeOf"/>, for a type that the generator did not see.</summary>
    /// <param name="type">The type.</param>
    /// <param name="generatedType">The type of the generated member, as the generated code writes it.</param>
    public static bool IsSameType(ITypeSymbol type, string generatedType) => IsSameType(TypeNames.Display(type), NullableTypeOf(type), generatedType);

    /// <summary>Whether the member can take the place of a generated one, so that the interface reaches it.</summary>
    public bool CanStandInFor(MemberSpec member) =>
        Use is ConsumerMemberUse.ReadAndWrite or ConsumerMemberUse.ImplementInterface && HasTypeOf(member);

    /// <summary>The generated member with this one in its place.</summary>
    public MemberSpec StandInFor(MemberSpec member) => member with
    {
        IsGenerated = false,
        NeedsForwarder = member.NeedsForwarder || Use != ConsumerMemberUse.ImplementInterface || Type != member.InterfaceType,
        IgnoresNullability = Type != member.InterfaceType,
        IsObsolete = IsObsolete,
        ExperimentalIds = ExperimentalIds,
    };

    /// <summary>
    /// The members declared on the Entity and those it can access on its base classes, at most one per name: the one
    /// that the name means inside the Entity.
    /// </summary>
    public static EquatableArray<ConsumerMember> FindAll(INamedTypeSymbol entity, INamedTypeSymbol entityAttribute, Compilation compilation, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var members = ImmutableArray.CreateBuilder<ConsumerMember>();
        var isFromBaseEntity = false;
        var isMissingTypeReported = true;
        for (INamedTypeSymbol? type = entity; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            isFromBaseEntity |= !SymbolEqualityComparer.Default.Equals(type, entity) && BaseEntity.FindAttribute(type, entityAttribute) is not null;

            foreach (var member in type.GetMembers())
            {
                if (TakesUpName(member, entity, compilation) && names.Add(member.Name))
                {
                    members.Add(From(member));
                }
            }

            // A missing type that the project writes, on its own members or in the library's base class that its last class
            // names, such as ThatBase<Missing>, is the compiler's to report, or UnseenTypeAnalyzer's when another generator
            // emits it. One that a library wrote can go unreported by both.
            if (IsInProject(type) && type.BaseType is { } baseType)
            {
                isMissingTypeReported = IsInProject(baseType) || TypeNames.HasMissingType(baseType);
            }
        }

        return new(members.ToImmutable());

        bool IsInProject(ISymbol symbol) => SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, compilation.Assembly);

        bool IsAccessible(ISymbol member) => IsAccessibleIn(entity, member, compilation);

        ConsumerMember From(ISymbol member)
        {
            var (type, use) = member switch
            {
                IPropertySymbol property => (property.Type, UseOf(property)),
                IFieldSymbol { IsConst: false, IsReadOnly: false, IsStatic: false } field => (field.Type, ConsumerMemberUse.ReadAndWrite),
                IFieldSymbol field => (field.Type, ConsumerMemberUse.None),
                _ => (null, ConsumerMemberUse.None),
            };

            var missingTypes = type is null ? null : TypeNames.MissingTypes(type);
            if (missingTypes is not null && isMissingTypeReported)
            {
                use = ConsumerMemberUse.Unknown;
            }

            // In an IDE, a member of a referenced project has a location too, but in that project's source.
            var location = IsInProject(member) ? member.Locations.FirstOrDefault(candidate => candidate.IsInSource) : null;
            return new(
                member.Name,
                use,
                type is null ? null : TypeNames.Display(type),
                type is null ? null : NullableTypeOf(type),
                missingTypes,
                IsMarkedObsolete(member),
                isFromBaseEntity,
                location is null ? null : LocationInfo.From(location))
            {
                ExperimentalIds = new([.. ObsoleteAttributes.FindExperimentalIds(member, entity)]),
            };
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

    /// <summary>The member that the name means inside the Entity, as <see cref="FindAll"/> finds it, or <see langword="null"/>.</summary>
    public static ISymbol? Find(INamedTypeSymbol entity, string name, Compilation compilation)
    {
        for (INamedTypeSymbol? type = entity; type is not null; type = type.BaseType)
        {
            if (type.GetMembers(name).FirstOrDefault(member => TakesUpName(member, entity, compilation)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsSameType(string? type, string? nullableType, string generatedType) => type == generatedType || nullableType == generatedType;

    private static string? NullableTypeOf(ITypeSymbol type) => type.IsReferenceType ? TypeNames.Nullable(type) : null;

    /// <summary>
    /// Whether the name of a member, of the Entity or of a base class, means that member inside the Entity, unless a class
    /// nearer to the Entity has one of that name. Constructors, accessors and explicit interface implementations take up no name.
    /// </summary>
    private static bool TakesUpName(ISymbol member, INamedTypeSymbol entity, Compilation compilation) =>
        member.CanBeReferencedByName
        && (SymbolEqualityComparer.Default.Equals(member.ContainingType, entity) || IsAccessibleIn(entity, member, compilation));

    private static bool IsAccessibleIn(INamedTypeSymbol entity, ISymbol member, Compilation compilation) =>
        compilation.IsSymbolAccessibleWithin(member, entity, throughType: member.IsStatic ? null : entity);

    /// <summary>Whether the member, an accessor of it, or one it overrides is obsolete: the compiler looks at the overridden one.</summary>
    private static bool IsMarkedObsolete(ISymbol member)
    {
        if (ObsoleteAttributes.IsObsolete(member))
        {
            return true;
        }

        for (var property = member as IPropertySymbol; property is not null; property = property.OverriddenProperty)
        {
            if (ObsoleteAttributes.IsObsolete(property) || ObsoleteAttributes.IsObsolete(property.GetMethod) || ObsoleteAttributes.IsObsolete(property.SetMethod))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Not known, because its type does not exist and that type is written in the project itself: on the member, or in the base class it is inherited through. The compiler reports that, so the generator does not report the member too; when another generator emits the type, <see cref="UnseenTypeAnalyzer"/> reports the member.</summary>
    Unknown,

    /// <summary>Read and set it from inside the Entity, so an explicit interface implementation can forward to it.</summary>
    ReadAndWrite,

    /// <summary>As <see cref="ReadAndWrite"/>, and as a public property it also implements an interface member of its name and type.</summary>
    ImplementInterface,
}
