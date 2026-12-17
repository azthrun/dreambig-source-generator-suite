using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// One limit on where a type can be used: the accessibility of the type itself, or of a type it contains or is nested
/// in. As data, since the type can come from the Entity defaults, which do not know the Entity.
/// </summary>
/// <param name="Accessibility">The declared accessibility, which is never public.</param>
/// <param name="Container">The type that contains the limited one, or <see langword="null"/> when it is not nested.</param>
/// <param name="IsInternalToProject">Whether the project can use the internal types of the assembly the type is in.</param>
internal sealed record AccessLimit(Accessibility Accessibility, string? Container, bool IsInternalToProject)
{
    /// <param name="type">The type.</param>
    /// <param name="project">The assembly being compiled, which every Entity that gets generated code is in.</param>
    public static IEnumerable<AccessLimit> FindAll(ITypeSymbol type, IAssemblySymbol project) =>
        TypeNames.NamedTypesIn(type)

            // The compiler reports a type that does not exist, and UnseenTypeAnalyzer one that another generator emits.
            .Where(named => named.TypeKind != TypeKind.Error && named.DeclaredAccessibility != Accessibility.Public)
            .Select(named => new AccessLimit(
                named.DeclaredAccessibility,
                named.ContainingType is { } container ? AccessScope.KeyOf(container) : null,
                SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, project) || named.ContainingAssembly.GivesAccessTo(project)))
            .Distinct();
}

/// <summary>
/// What limits where an Entity, and so its public members, can be used: the accessibility of the Entity, or of a type
/// that contains it, when that is not public.
/// </summary>
/// <param name="Accessibility">The declared accessibility.</param>
/// <param name="Enclosing">For a private type, the types around it, whose code is all that can use it.</param>
/// <param name="Families">The types whose subclasses include all the code that can use it through <see langword="protected"/> or <see langword="private"/>.</param>
internal sealed record AccessScope(Accessibility Accessibility, EquatableArray<string> Enclosing, EquatableArray<string> Families)
{
    public static EquatableArray<AccessScope> FindAll(INamedTypeSymbol entity) =>
        new([.. SelfAndContaining(entity).Where(type => type.DeclaredAccessibility != Accessibility.Public).Select(From)]);

    public static string KeyOf(INamedTypeSymbol type) => DocumentationCommentId.CreateReferenceId(type.OriginalDefinition);

    /// <summary>
    /// Whether all code within the scope is also within the limit, so that the limit does not matter there. As for the
    /// compiler, one scope has to be within the whole limit: an internal type around a protected Entity does not add up to
    /// <see langword="private protected"/>.
    /// </summary>
    public bool IsWithin(AccessLimit limit)
    {
        var isInProject = limit.IsInternalToProject && Accessibility is Accessibility.Internal or Accessibility.ProtectedAndInternal or Accessibility.Private;
        var isInFamily = limit.Container is { } container && Families.Contains(container);
        var isOnlyInFamily = isInFamily && Accessibility != Accessibility.ProtectedOrInternal;
        return limit.Accessibility switch
        {
            Accessibility.Internal => isInProject,
            Accessibility.Protected => isOnlyInFamily,
            Accessibility.ProtectedAndInternal => isInProject && isOnlyInFamily,
            Accessibility.ProtectedOrInternal => isInProject || isOnlyInFamily || (isInFamily && limit.IsInternalToProject),
            Accessibility.Private => limit.Container is { } enclosing && Enclosing.Contains(enclosing),
            _ => throw new InvalidOperationException($"{limit.Accessibility} is no limit."),
        };
    }

    private static AccessScope From(INamedTypeSymbol type)
    {
        var containing = type.ContainingType is { } container ? SelfAndContaining(container).ToList() : [];
        var families = type.DeclaredAccessibility switch
        {
            Accessibility.Private => containing,
            Accessibility.Internal => [],
            _ => containing.Take(1),
        };
        return new(
            type.DeclaredAccessibility,
            type.DeclaredAccessibility == Accessibility.Private ? new([.. containing.Select(KeyOf)]) : default,
            new([.. families.SelectMany(SelfAndInherited).Select(KeyOf).Distinct(StringComparer.Ordinal)]));
    }

    private static IEnumerable<INamedTypeSymbol> SelfAndContaining(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            yield return current;
        }
    }

    /// <summary>The type and all it inherits from. The protected members of an interface are for the types that implement it too.</summary>
    private static IEnumerable<INamedTypeSymbol> SelfAndInherited(INamedTypeSymbol type)
    {
        foreach (var implemented in type.AllInterfaces)
        {
            yield return implemented;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }
}
