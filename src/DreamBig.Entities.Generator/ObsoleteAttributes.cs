using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DreamBig.Entities.Generator;

/// <summary>Reads the attributes that make the compiler report every use of what they are on: <c>[Obsolete]</c> and <c>[Experimental]</c>.</summary>
internal static class ObsoleteAttributes
{
    /// <summary>Whether the symbol itself has <c>[Obsolete]</c>.</summary>
    public static bool IsObsolete(ISymbol? symbol) => symbol is not null && symbol.GetAttributes().Any(IsObsoleteAttribute);

    /// <summary>Whether the type or a containing type is obsolete. Code in it may use obsolete types, also those whose use is an error.</summary>
    public static bool IsInObsoleteCode(INamedTypeSymbol? type)
    {
        for (; type is not null; type = type.ContainingType)
        {
            if (IsObsolete(type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether using the type is an error, because it or a type in it has <c>[Obsolete("...", true)]</c>. Nothing can suppress that error.</summary>
    public static bool IsErrorToUse(ITypeSymbol type) =>
        TypeNames.NamedTypesIn(type)
            .SelectMany(named => named.GetAttributes())
            .Any(attribute => IsObsoleteAttribute(attribute) && attribute.ConstructorArguments is { Length: 2 } arguments && arguments[1].Value is true);

    /// <summary>
    /// The IDs that the author of the type, or of a type in it, chose for the report that it is obsolete or experimental,
    /// in a fixed order. Leaves out an ID that a <c>#pragma warning</c> cannot name.
    /// </summary>
    public static IEnumerable<string> FindCustomIds(ITypeSymbol type) =>
        TypeNames.NamedTypesIn(type)
            .SelectMany(named => named.GetAttributes().Concat(AttributesOnAssemblyOf(named)))
            .Select(CustomIdOf)
            .OfType<string>()
            .Where(id => SyntaxFacts.IsValidIdentifier(id) && SyntaxFacts.GetPreprocessorKeywordKind(id) == SyntaxKind.None)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal);

    /// <summary>An assembly or module can be experimental as a whole, and then each of its types is.</summary>
    private static IEnumerable<AttributeData> AttributesOnAssemblyOf(INamedTypeSymbol type) =>
        new ISymbol?[] { type.ContainingModule, type.ContainingAssembly }
            .OfType<ISymbol>()
            .SelectMany(symbol => symbol.GetAttributes())
            .Where(IsExperimentalAttribute);

    private static string? CustomIdOf(AttributeData attribute) =>
        IsObsoleteAttribute(attribute) ? attribute.NamedArguments.FirstOrDefault(argument => argument.Key == "DiagnosticId").Value.Value as string
        : IsExperimentalAttribute(attribute) ? attribute.ConstructorArguments.FirstOrDefault().Value as string
        : null;

    private static bool IsObsoleteAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "ObsoleteAttribute", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    private static bool IsExperimentalAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "ExperimentalAttribute", ContainingType: null } type && type.ContainingNamespace.ToDisplayString() == "System.Diagnostics.CodeAnalysis";
}
