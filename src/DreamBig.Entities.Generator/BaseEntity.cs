using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>An Entity that another Entity derives from, as data in the derived Entity's pipeline model.</summary>
/// <param name="Name">See <see cref="EntityTarget"/>; likewise the next two.</param>
/// <param name="DisplayName">The base Entity's name as a message shows it.</param>
/// <param name="Settings">The settings written on the base Entity's <c>[Entity]</c>.</param>
/// <param name="InvalidSettings">The names of those settings with a value they cannot have, which is reported on the base Entity.</param>
/// <param name="AssemblyDefaults">The Entity defaults of the referenced assembly the base Entity is in, or <see langword="null"/> when it is in the same project as the derived Entity.</param>
internal sealed record BaseEntity(string Name, string DisplayName, DeclaredSettings Settings, EquatableArray<string> InvalidSettings, DeclaredSettings? AssemblyDefaults)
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
                    DeclaredSettings.From(attribute),

                    // A referenced assembly compiled, so its settings are valid.
                    sameProject ? new([.. DeclaredSettings.FindInvalid(attribute, compilation, cancellationToken).Select(invalid => invalid.Setting)]) : default,
                    sameProject ? null : DefaultsOf(type.ContainingAssembly, entityAttribute)));
            }
        }

        return new(bases.ToImmutable());
    }

    /// <summary>The type's own <c>[Entity]</c>, or <see langword="null"/> when it is not an Entity.</summary>
    public static AttributeData? FindAttribute(INamedTypeSymbol type, INamedTypeSymbol entityAttribute) =>
        type.GetAttributes().FirstOrDefault(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, entityAttribute));

    private static DeclaredSettings DefaultsOf(IAssemblySymbol assembly, INamedTypeSymbol entityAttribute)
    {
        var attribute = assembly.GetAttributes().FirstOrDefault(candidate =>
            candidate.AttributeClass is { Name: "EntityDefaultsAttribute" } type
            && SymbolEqualityComparer.Default.Equals(type.ContainingNamespace, entityAttribute.ContainingNamespace));
        return attribute is null ? DeclaredSettings.None : DeclaredSettings.From(attribute);
    }
}
