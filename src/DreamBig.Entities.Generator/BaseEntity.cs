using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>An Entity that another Entity derives from, as data in the derived Entity's pipeline model.</summary>
/// <param name="Name">See <see cref="EntityTarget"/>.</param>
/// <param name="DisplayName">The base Entity's name as a message shows it.</param>
/// <param name="Settings">The settings written on the base Entity's <c>[Entity]</c>.</param>
/// <param name="InaccessibleMembers">The names of the members the base Entity has without the generator, its own or inherited, that the derived Entity cannot access; only for one in the same project, since the compiler does not load all of them from a referenced assembly.</param>
/// <param name="AssemblyDefaults">The Entity defaults of the referenced assembly the base Entity is in, or <see langword="null"/> when it is in the same project as the derived Entity.</param>
internal sealed record BaseEntity(string Name, string DisplayName, DeclaredSettings Settings, EquatableArray<string> InaccessibleMembers, DeclaredSettings? AssemblyDefaults)
{
    /// <summary>
    /// Every base class that is an Entity, the root of the hierarchy first. Only the attributes are read, not the
    /// generated members: those of a base Entity in the same project are not visible to the generator.
    /// </summary>
    public static EquatableArray<BaseEntity> FindAll(INamedTypeSymbol entity, INamedTypeSymbol entityAttribute, Compilation compilation, CancellationToken cancellationToken)
    {
        var bases = ImmutableArray.CreateBuilder<BaseEntity>();
        for (var type = entity.BaseType; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (FindAttribute(type, entityAttribute) is { } attribute)
            {
                var sameProject = SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, entity.ContainingAssembly);
                bases.Insert(0, new(
                    type.Name,
                    type.OriginalDefinition.ToDisplayString(),
                    DeclaredSettings.From(attribute, compilation.Assembly, isReferenced: !sameProject, ObsoleteAttributes.IsInObsoleteCode(type)),
                    sameProject ? new([.. FindInaccessibleMembers(type, entity, compilation, cancellationToken)]) : default,
                    sameProject ? null : DefaultsOf(type.ContainingAssembly, compilation.Assembly)));
            }
        }

        return new(bases.ToImmutable());
    }

    /// <summary>The type's own <c>[Entity]</c>, or <see langword="null"/> when it is not an Entity.</summary>
    public static AttributeData? FindAttribute(INamedTypeSymbol type, INamedTypeSymbol entityAttribute) =>
        type.GetAttributes().FirstOrDefault(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, entityAttribute));

    /// <summary>As <see cref="FindAttribute(INamedTypeSymbol, INamedTypeSymbol)"/>, where the attribute's own symbol is not at hand.</summary>
    public static AttributeData? FindAttribute(INamedTypeSymbol type) =>
        type.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { Name: "EntityAttribute" } found && IsInProductNamespace(found));

    private static bool IsInProductNamespace(INamedTypeSymbol type) =>
        type.ContainingNamespace is { Name: "Entities", ContainingNamespace: { Name: "DreamBig", ContainingNamespace.IsGlobalNamespace: true } };

    private static IEnumerable<string> FindInaccessibleMembers(INamedTypeSymbol baseEntity, INamedTypeSymbol entity, Compilation compilation, CancellationToken cancellationToken)
    {
        for (var type = baseEntity; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var member in type.GetMembers())
            {
                if (member.CanBeReferencedByName && IsAccessibleWithin(member, baseEntity) && !IsAccessibleWithin(member, entity))
                {
                    yield return member.Name;
                }
            }
        }

        bool IsAccessibleWithin(ISymbol member, INamedTypeSymbol within) =>
            compilation.IsSymbolAccessibleWithin(member, within, throughType: member.IsStatic ? null : within);
    }

    /// <summary>The <c>[assembly: EntityDefaults]</c> of an assembly, or <see langword="null"/> when it has none.</summary>
    public static AttributeData? FindDefaultsAttribute(IAssemblySymbol assembly) =>
        assembly.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { Name: "EntityDefaultsAttribute" } found && IsInProductNamespace(found));

    private static DeclaredSettings DefaultsOf(IAssemblySymbol assembly, IAssemblySymbol project) =>
        FindDefaultsAttribute(assembly) is { } attribute ? DeclaredSettings.From(attribute, project, isReferenced: true) : DeclaredSettings.None;
}
