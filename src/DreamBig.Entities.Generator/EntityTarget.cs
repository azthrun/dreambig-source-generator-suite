using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for one type marked with <c>[Entity]</c>. Holds only value-equatable data, never symbols, syntax
/// nodes, or a <see cref="Location"/>, so an unchanged Entity stays cached across edits.
/// </summary>
/// <param name="Namespace">Containing namespace as declared (keywords keep their <c>@</c>), or <see langword="null"/> for the global namespace.</param>
/// <param name="ContainingTypes">Declarations of the containing types, outermost first, e.g. <c>class Outer&lt;TKey&gt;</c>.</param>
/// <param name="Declaration">Declaration of the Entity itself, e.g. <c>class Order&lt;T&gt;</c> or <c>record Order</c>.</param>
/// <param name="HintName">Generated file name: the namespace-qualified metadata name, then <c>.ENT.g.cs</c>.</param>
/// <param name="Problems">Why the generator cannot extend the Entity; when any, it reports them and generates nothing.</param>
internal sealed record EntityTarget(
    string? Namespace,
    EquatableArray<string> ContainingTypes,
    string Declaration,
    string HintName,
    EquatableArray<EntityProblem> Problems)
{
    /// <summary>
    /// Namespace display without keyword escaping: <c>namespace @class;</c> must give the hint name
    /// <c>class.Order...</c>, since <c>@</c> is not allowed in a hint name.
    /// </summary>
    private static readonly SymbolDisplayFormat HintNamespaceFormat =
        new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    /// <summary>A type's name as declared, keywords escaped, with its type parameters but no containing types.</summary>
    private static readonly SymbolDisplayFormat DeclarationFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    public static EntityTarget From(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var symbol = (INamedTypeSymbol)context.TargetSymbol;
        var syntax = (TypeDeclarationSyntax)context.TargetNode;
        var global = symbol.ContainingNamespace.IsGlobalNamespace;

        var containing = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        for (var type = symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            containing.Insert(0, type);
        }

        var metadataName = string.Join("+", containing.Select(type => type.MetadataName).Concat([symbol.MetadataName]));
        var entityName = symbol.ToDisplayString();

        var problems = ImmutableArray.CreateBuilder<EntityProblem>();
        if (symbol.TypeKind == TypeKind.Struct)
        {
            // Not an Entity at all, so whether it is partial does not matter.
            problems.Add(new(Diagnostics.EntityMustBeAClass, syntax.Identifier.GetLocation(), entityName));
        }
        else
        {
            AddPartialProblems(problems, syntax, containing, entityName, cancellationToken);
        }

        // The generated code needs C# 8 (nullable reference types); the Entity's own file has the project's version.
        var languageVersion = ((CSharpParseOptions)syntax.SyntaxTree.Options).LanguageVersion;
        if (languageVersion < LanguageVersion.CSharp8)
        {
            problems.Add(new(Diagnostics.LanguageVersionTooLow, syntax.Identifier.GetLocation(), entityName, languageVersion.ToDisplayString()));
        }

        return new EntityTarget(
            global ? null : symbol.ContainingNamespace.ToDisplayString(),
            new([.. containing.Select(Declare)]),
            Declare(symbol),
            $"{(global ? metadataName : $"{symbol.ContainingNamespace.ToDisplayString(HintNamespaceFormat)}.{metadataName}")}.ENT.g.cs",
            new(problems.ToImmutable()));
    }

    private static void AddPartialProblems(
        ImmutableArray<EntityProblem>.Builder problems,
        TypeDeclarationSyntax syntax,
        IEnumerable<INamedTypeSymbol> containing,
        string entityName,
        CancellationToken cancellationToken)
    {
        foreach (var type in containing)
        {
            if (FirstNonPartialDeclaration(type, cancellationToken) is { } declaration)
            {
                problems.Add(new(Diagnostics.EntityMustBePartial, declaration.Identifier.GetLocation(), type.ToDisplayString(), entityName));
            }
        }

        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            problems.Add(new(Diagnostics.EntityMustBePartial, syntax.Identifier.GetLocation(), entityName, entityName));
        }
    }

    private static TypeDeclarationSyntax? FirstNonPartialDeclaration(INamedTypeSymbol type, CancellationToken cancellationToken) =>
        type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(declaration => !declaration.Modifiers.Any(SyntaxKind.PartialKeyword));

    private static string Declare(INamedTypeSymbol type)
    {
        var keyword = type switch
        {
            { TypeKind: TypeKind.Interface } => "interface",
            { TypeKind: TypeKind.Struct, IsRecord: true } => "record struct",
            { TypeKind: TypeKind.Struct, IsRefLikeType: true } => "ref struct",
            { TypeKind: TypeKind.Struct } => "struct",
            { IsRecord: true } => "record",
            _ => "class",
        };

        return $"{keyword} {type.ToDisplayString(DeclarationFormat)}";
    }
}
