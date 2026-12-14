using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// A generic interface that the Entity has from the Consumer. C# takes it and one that differs only in nullability for
/// the same interface and warns about the difference, so the generated part has to follow the Consumer's.
/// </summary>
/// <param name="Key">The interface without nullable annotations, e.g. <c>global::DreamBig.Entities.IHasId&lt;string&gt;</c>; see <see cref="KeyOf"/>.</param>
/// <param name="TypeArgument">Its type argument, as the generated code writes it.</param>
internal sealed record ListedInterface(string Key, string TypeArgument)
{
    /// <summary>
    /// The interfaces with one type argument that the Entity lists, directly or through another interface, or implements
    /// a member of explicitly. Leaves out those from code without nullable annotations, which fit any nullability, and
    /// those of a base class, which the Entity can list again with another nullability.
    /// </summary>
    public static EquatableArray<ListedInterface> FindAll(INamedTypeSymbol entity)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var listed = ImmutableArray.CreateBuilder<ListedInterface>();
        var candidates = entity.Interfaces
            .SelectMany(candidate => candidate.AllInterfaces.Insert(0, candidate))
            .Concat(ExplicitImplementations(entity).Select(member => member.ContainingType));
        foreach (var candidate in candidates)
        {
            if (candidate.TypeArguments.Length == 1 && TypeNames.HasNullability(candidate.TypeArguments[0]) && keys.Add(KeyOf(candidate)))
            {
                listed.Add(new(KeyOf(candidate), TypeNames.Display(candidate.TypeArguments[0])));
            }
        }

        return new(listed.ToImmutable());
    }

    /// <summary>The interface properties the Entity itself implements explicitly, as <c>Key.Name</c>.</summary>
    public static IEnumerable<string> FindImplementedMembers(INamedTypeSymbol entity) =>
        ExplicitImplementations(entity).Select(member => $"{KeyOf(member.ContainingType)}.{member.Name}");

    private static string KeyOf(INamedTypeSymbol type) => TypeNames.WithoutNullability(type);

    private static IEnumerable<IPropertySymbol> ExplicitImplementations(INamedTypeSymbol entity) =>
        entity.GetMembers().OfType<IPropertySymbol>().SelectMany(property => property.ExplicitInterfaceImplementations);
}
