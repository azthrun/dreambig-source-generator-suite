using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DreamBig.Entities.Generator;

/// <summary>Reads the attributes that make the compiler report every use of what they are on: <c>[Obsolete]</c> and <c>[Experimental]</c>.</summary>
internal static class ObsoleteAttributes
{
    /// <summary>Whether the symbol itself has <c>[Obsolete]</c>.</summary>
    public static bool IsObsolete(ISymbol? symbol) => symbol is not null && symbol.GetAttributes().Any(IsObsoleteAttribute);

    /// <summary>Whether the type or a containing type is obsolete. Code in it may use obsolete types, also those whose use is an error.</summary>
    public static bool IsInObsoleteCode(INamedTypeSymbol? type) => SelfAndContainingTypes(type).Any(IsObsolete);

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
        PragmaIds(TypeNames.NamedTypesIn(type)
            .SelectMany(named => named.GetAttributes().Concat(ExperimentalAttributesOnModuleOrAssemblyOf(named)))
            .Select(CustomIdOf));

    /// <summary>
    /// The IDs under which the compiler reports a use of the member as experimental in code of the Entity, in a fixed
    /// order. For a property that overrides another, the compiler looks only at the one that is overridden first, and at
    /// its accessors. It takes the ID of a symbol's own <c>[Experimental]</c>, else of its module's, else of its assembly's,
    /// and none for a symbol that has <c>[Obsolete]</c> too. It reports none in code that is experimental itself. Leaves out
    /// an ID that a <c>#pragma warning</c> cannot name.
    /// </summary>
    public static IEnumerable<string> FindExperimentalIds(ISymbol member, INamedTypeSymbol entity) =>
        IsInExperimentalCode(entity) ? [] : PragmaIds(SymbolsReportedFor(member).Select(ExperimentalIdOf));

    /// <summary>
    /// Whether the type, a containing type, or its module or assembly is experimental, and not obsolete as well, so that
    /// the compiler reports no use of experimental code in it.
    /// </summary>
    private static bool IsInExperimentalCode(INamedTypeSymbol type) =>
        SelfAndContainingTypes(type).Any(candidate => !IsObsolete(candidate) && candidate.GetAttributes().Any(IsExperimentalAttribute))
        || ExperimentalAttributesOnModuleOrAssemblyOf(type).Any();

    /// <summary>The type, then each type that contains it, innermost first.</summary>
    private static IEnumerable<INamedTypeSymbol> SelfAndContainingTypes(INamedTypeSymbol? type)
    {
        for (; type is not null; type = type.ContainingType)
        {
            yield return type;
        }
    }

    private static IEnumerable<ISymbol> SymbolsReportedFor(ISymbol member)
    {
        if (member is not IPropertySymbol property)
        {
            yield return member;
            yield break;
        }

        while (property.OverriddenProperty is { } overridden)
        {
            property = overridden;
        }

        yield return property;
        if (property.GetMethod is { } get)
        {
            yield return get;
        }

        if (property.SetMethod is { } set)
        {
            yield return set;
        }
    }

    /// <summary>The ID under which the compiler reports a use of the symbol as experimental, or <see langword="null"/>.</summary>
    private static string? ExperimentalIdOf(ISymbol symbol)
    {
        if (IsObsolete(symbol))
        {
            return null;
        }

        var attribute = new[] { symbol }.Concat(ModuleThenAssemblyOf(symbol))
            .Select(candidate => candidate.GetAttributes().FirstOrDefault(IsExperimentalAttribute))
            .FirstOrDefault(found => found is not null);
        return attribute is null ? null : CustomIdOf(attribute);
    }

    /// <summary>The IDs that a <c>#pragma warning</c> can name, once each, in a fixed order.</summary>
    private static IEnumerable<string> PragmaIds(IEnumerable<string?> ids) =>
        ids.OfType<string>()
            .Where(id => SyntaxFacts.IsValidIdentifier(id) && SyntaxFacts.GetPreprocessorKeywordKind(id) == SyntaxKind.None)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal);

    /// <summary>
    /// The <c>[Experimental]</c> attributes on the module and the assembly that contain the symbol, a type or a member.
    /// A module or assembly can be experimental as a whole, and then each of its types and members is.
    /// </summary>
    private static IEnumerable<AttributeData> ExperimentalAttributesOnModuleOrAssemblyOf(ISymbol symbol) =>
        ModuleThenAssemblyOf(symbol)
            .SelectMany(container => container.GetAttributes())
            .Where(IsExperimentalAttribute);

    /// <summary>The module, then the assembly, that contain the symbol, leaving out one it has not got.</summary>
    private static IEnumerable<ISymbol> ModuleThenAssemblyOf(ISymbol symbol) =>
        new ISymbol?[] { symbol.ContainingModule, symbol.ContainingAssembly }.OfType<ISymbol>();

    private static string? CustomIdOf(AttributeData attribute) =>
        IsObsoleteAttribute(attribute) ? attribute.NamedArguments.FirstOrDefault(argument => argument.Key == "DiagnosticId").Value.Value as string
        : IsExperimentalAttribute(attribute) ? attribute.ConstructorArguments.FirstOrDefault().Value as string
        : null;

    private static bool IsObsoleteAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "ObsoleteAttribute", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    private static bool IsExperimentalAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "ExperimentalAttribute", ContainingType: null } type && type.ContainingNamespace.ToDisplayString() == "System.Diagnostics.CodeAnalysis";
}
