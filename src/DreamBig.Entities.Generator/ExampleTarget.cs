using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for one marked class or record class. Holds only value-equatable data (strings, booleans, spans), never symbols,
/// syntax nodes, or a <see cref="Microsoft.CodeAnalysis.Location"/>, so an unchanged class stays cached across edits.
/// </summary>
/// <param name="Namespace">Containing namespace, or <see langword="null"/> for the global namespace.</param>
/// <param name="Keyword">Declaration keyword for the generated part: <c>class</c>, or <c>record</c> for a record class.</param>
/// <param name="Name">Simple type name, e.g. <c>Target</c>.</param>
/// <param name="Declaration">Name as declared, with type parameters, e.g. <c>Target&lt;T&gt;</c>.</param>
/// <param name="HintName">Generated file name, <c>&lt;TypeName&gt;.ENT.g.cs</c> with the namespace-qualified metadata name.</param>
/// <param name="IsPartialTopLevel">Whether the generator can extend the class.</param>
/// <param name="Location">Where to report a diagnostic about the class.</param>
internal sealed record ExampleTarget(
    string? Namespace,
    string Keyword,
    string Name,
    string Declaration,
    string HintName,
    bool IsPartialTopLevel,
    LocationInfo Location)
{
    /// <summary>
    /// Namespace display without keyword escaping: <c>namespace @class;</c> must give the hint name
    /// <c>class.Target...</c>, since <c>@</c> is not allowed in a hint name.
    /// </summary>
    private static readonly SymbolDisplayFormat HintNamespaceFormat =
        new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    public static ExampleTarget From(GeneratorAttributeSyntaxContext context)
    {
        var symbol = (INamedTypeSymbol)context.TargetSymbol;
        var syntax = (TypeDeclarationSyntax)context.TargetNode;
        var global = symbol.ContainingNamespace.IsGlobalNamespace;

        // Escaped (`@class`) for the generated `namespace` line, unescaped for the hint name.
        var ns = global ? null : symbol.ContainingNamespace.ToDisplayString();
        var qualified = global ? symbol.MetadataName : $"{symbol.ContainingNamespace.ToDisplayString(HintNamespaceFormat)}.{symbol.MetadataName}";

        return new ExampleTarget(
            ns,
            syntax is RecordDeclarationSyntax ? "record" : "class",
            symbol.Name,
            symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            $"{qualified}.ENT.g.cs",
            syntax.Modifiers.Any(SyntaxKind.PartialKeyword) && symbol.ContainingType is null,
            LocationInfo.From(syntax.Identifier.GetLocation()));
    }
}

/// <summary>A value-equatable stand-in for <see cref="Microsoft.CodeAnalysis.Location"/>, which holds its syntax tree.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
