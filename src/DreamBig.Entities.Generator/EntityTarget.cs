using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for one type marked with <c>[Entity]</c>. Holds only value-equatable data, never symbols, syntax
/// nodes, or a <see cref="Location"/>, so an unchanged Entity stays cached across edits that do not move it.
/// </summary>
/// <param name="Namespace">Containing namespace as declared (keywords keep their <c>@</c>), or <see langword="null"/> for the global namespace.</param>
/// <param name="ContainingTypes">Declarations of the containing types, outermost first, e.g. <c>class Outer&lt;TKey&gt;</c>.</param>
/// <param name="Declaration">Declaration of the Entity itself, e.g. <c>class Order&lt;T&gt;</c> or <c>record Order</c>.</param>
/// <param name="Name">The Entity's own name, without type parameters or keyword escaping, for the Name templates.</param>
/// <param name="TypeName">The Entity's type as the generated code refers to it, e.g. <c>global::Shop.Order&lt;T&gt;</c>.</param>
/// <param name="DisplayName">The Entity's name as a message shows it, with its namespace and containing types.</param>
/// <param name="Location">The Entity's name in the Consumer's code.</param>
/// <param name="ConsumerMembers">The members the Entity already has, which the generated ones must not collide with.</param>
/// <param name="ImplementedMembers">The interface members the Entity implements explicitly, without nullability, e.g. <c>global::DreamBig.Entities.IHasId&lt;long&gt;.Id</c>.</param>
/// <param name="ListedInterfaces">The interfaces the Entity already has, whose nullability the generated part follows.</param>
/// <param name="EqualityObstacles">What the Entity has that is in the way of Id equality, as a message lists it; see <see cref="IdEquality.FindObstacles"/>.</param>
/// <param name="TypeParameters">The names of the Entity's own type parameters, without keyword escaping.</param>
/// <param name="OwnAccessors">The accessors of the members the Entity declares itself, which take up a name a generated member cannot have.</param>
/// <param name="AccessorNamedMembers">The members the Entity declares itself that have a name like that of an accessor, which an accessor of a generated member then cannot have.</param>
/// <param name="IsRecord">Whether the Entity is a record.</param>
/// <param name="IsSealed">Whether the Entity is sealed, on any of its parts, so no type can derive from it.</param>
/// <param name="IsInObsoleteCode">Whether the Entity or a containing type is obsolete, so that its code may use any obsolete type.</param>
/// <param name="AccessScopes">What limits where the Entity can be used, which the types of its public members must not be limited more than; none when the Entity is public.</param>
/// <param name="Bases">The Entities it derives from, the root of the hierarchy first.</param>
/// <param name="Settings">The settings written on <c>[Entity]</c> itself, without the Entity defaults.</param>
/// <param name="SettingLocations">Where each of those settings is, for a problem that depends on the Entity defaults or a base Entity.</param>
/// <param name="HintName">Generated file name: the namespace-qualified metadata name, then <c>.ENT.g.cs</c>.</param>
/// <param name="Problems">Why the generator cannot extend the Entity; when any, it reports them and generates nothing.</param>
internal sealed record EntityTarget(
    string? Namespace,
    EquatableArray<TypeDeclaration> ContainingTypes,
    TypeDeclaration Declaration,
    string Name,
    string TypeName,
    string DisplayName,
    LocationInfo Location,
    EquatableArray<ConsumerMember> ConsumerMembers,
    EquatableArray<string> ImplementedMembers,
    EquatableArray<ListedInterface> ListedInterfaces,
    EquatableArray<string> EqualityObstacles,
    EquatableArray<string> TypeParameters,
    EquatableArray<OwnAccessor> OwnAccessors,
    EquatableArray<AccessorNamedMember> AccessorNamedMembers,
    bool IsRecord,
    bool IsSealed,
    bool IsInObsoleteCode,
    EquatableArray<AccessScope> AccessScopes,
    EquatableArray<BaseEntity> Bases,
    DeclaredSettings Settings,
    EquatableArray<SettingLocation> SettingLocations,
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
            // Not an Entity at all, so its modifiers and settings do not matter.
            problems.Add(new(Diagnostics.EntityMustBeAClass, syntax.Identifier.GetLocation(), entityName));
        }
        else if (symbol.IsStatic)
        {
            // Likewise not an Entity. One part with the modifier makes the whole type static, and it need not be this one.
            var declaration = Declarations(symbol, cancellationToken).First(part => part.Modifiers.Any(SyntaxKind.StaticKeyword));
            problems.Add(new(Diagnostics.EntityMustNotBeStatic, declaration.Identifier.GetLocation(), entityName));
        }
        else
        {
            AddPartialProblems(problems, syntax, containing, entityName, cancellationToken);
            AddFileLocalProblems(problems, symbol, syntax, containing, entityName, cancellationToken);
            problems.AddRange(DeclaredSettings.FindInvalid(context.Attributes[0], context.SemanticModel.Compilation, cancellationToken)
                .Select(invalid => invalid.ToProblem(entityName)));
        }

        // The generated code needs C# 8 (nullable reference types); the Entity's own file has the project's version.
        var languageVersion = ((CSharpParseOptions)syntax.SyntaxTree.Options).LanguageVersion;
        if (languageVersion < LanguageVersion.CSharp8)
        {
            problems.Add(new(Diagnostics.LanguageVersionTooLow, syntax.Identifier.GetLocation(), entityName, languageVersion.ToDisplayString()));
        }

        var namespacePrefix = global ? string.Empty : symbol.ContainingNamespace.ToDisplayString(HintNamespaceFormat) + ".";

        var bases = BaseEntity.FindAll(symbol, context.Attributes[0].AttributeClass!, context.SemanticModel.Compilation, cancellationToken);

        var isInObsoleteCode = ObsoleteAttributes.IsInObsoleteCode(symbol);

        return new EntityTarget(
            global ? null : symbol.ContainingNamespace.ToDisplayString(),
            new([.. containing.Select(DeclarationOf)]),
            DeclarationOf(symbol),
            symbol.Name,
            TypeNames.Display(symbol),
            entityName,
            LocationInfo.From(syntax.Identifier.GetLocation()),
            ConsumerMember.FindAll(symbol, context.Attributes[0].AttributeClass!, context.SemanticModel.Compilation, cancellationToken),
            new([.. ListedInterface.FindImplementedMembers(symbol)]),
            ListedInterface.FindAll(symbol),
            new([.. IdEquality.FindObstacles(symbol, context.SemanticModel.Compilation, cancellationToken)]),
            new([.. symbol.TypeParameters.Select(parameter => parameter.Name)]),
            new([.. OwnAccessor.FindAll(symbol)]),
            new([.. AccessorNamedMember.FindAll(symbol)]),
            symbol.IsRecord,
            symbol.IsSealed,
            isInObsoleteCode,
            AccessScope.FindAll(symbol),
            bases,
            DeclaredSettings.From(context.Attributes[0], context.SemanticModel.Compilation.Assembly, isInObsoleteCode: isInObsoleteCode),
            new([.. DeclaredSettings.FindLocations(context.Attributes[0], cancellationToken)]),
            $"{namespacePrefix}{metadataName}.ENT.g.cs",
            new(problems.ToImmutable()));
    }

    /// <summary>The interface of the given <see cref="ListedInterface.Key"/> that the Entity already has, or <see langword="null"/>.</summary>
    public ListedInterface? FindListed(string key) => ListedInterfaces.FirstOrDefault(listed => listed.Key == key);

    /// <summary>Where to report a problem with a setting: its argument on the Entity, or the Entity's name when the setting is not there.</summary>
    public LocationInfo LocationOf(string setting) =>
        SettingLocations.FirstOrDefault(candidate => candidate.Setting == setting)?.Location ?? Location;

    private static void AddPartialProblems(
        ImmutableArray<EntityProblem>.Builder problems,
        TypeDeclarationSyntax syntax,
        IEnumerable<INamedTypeSymbol> containing,
        string entityName,
        CancellationToken cancellationToken)
    {
        foreach (var type in containing)
        {
            if (Declarations(type, cancellationToken).FirstOrDefault(part => !part.Modifiers.Any(SyntaxKind.PartialKeyword)) is { } declaration)
            {
                problems.Add(new(Diagnostics.ContainingTypeMustBePartial, declaration.Identifier.GetLocation(), type.ToDisplayString(), entityName));
            }
        }

        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            problems.Add(new(Diagnostics.EntityMustBePartial, syntax.Identifier.GetLocation(), entityName));
        }
    }

    /// <summary>
    /// A file-local type exists only in its own file, so no generated part can extend it or a type nested in it. Its
    /// metadata name is also not allowed in a hint name, so it must always be a problem: <c>AddSource</c> would throw,
    /// and every Entity would lose its generated part.
    /// </summary>
    private static void AddFileLocalProblems(
        ImmutableArray<EntityProblem>.Builder problems,
        INamedTypeSymbol symbol,
        TypeDeclarationSyntax syntax,
        IEnumerable<INamedTypeSymbol> containing,
        string entityName,
        CancellationToken cancellationToken)
    {
        foreach (var type in containing.Where(type => type.IsFileLocal))
        {
            var declaration = Declarations(type, cancellationToken).First(part => part.Modifiers.Any(SyntaxKind.FileKeyword));
            problems.Add(new(Diagnostics.ContainingTypeMustNotBeFileLocal, declaration.Identifier.GetLocation(), type.ToDisplayString(), entityName));
        }

        if (symbol.IsFileLocal)
        {
            problems.Add(new(Diagnostics.EntityMustNotBeFileLocal, syntax.Identifier.GetLocation(), entityName));
        }
    }

    private static IEnumerable<TypeDeclarationSyntax> Declarations(INamedTypeSymbol type, CancellationToken cancellationToken) =>
        type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>();

    private static TypeDeclaration DeclarationOf(INamedTypeSymbol type)
    {
        var keyword = type switch
        {
            { TypeKind: TypeKind.Interface } => "interface",
            { TypeKind: TypeKind.Struct, IsRecord: true } => "record struct",
            { TypeKind: TypeKind.Struct } => "struct",
            { IsRecord: true } => "record",
            _ => "class",
        };

        // ref goes before partial, so it is kept apart from the keyword; readonly, which also goes before partial,
        // need not be repeated, so it stays on the Consumer's part alone.
        var modifier = type.IsRefLikeType ? "ref" : null;

        return new(modifier, keyword, type.ToDisplayString(DeclarationFormat));
    }
}

/// <summary>How a generated part re-declares a type: <c>[Modifier] partial Keyword Name</c>.</summary>
/// <param name="Modifier">A modifier the generated part repeats, which C# puts before <c>partial</c> (<c>ref</c>), or <see langword="null"/>.</param>
/// <param name="Keyword">The type's keyword, e.g. <c>class</c>, <c>record</c>, or <c>record struct</c>.</param>
/// <param name="Name">The type's name as declared, keywords escaped, with its type parameters.</param>
internal sealed record TypeDeclaration(string? Modifier, string Keyword, string Name)
{
    /// <summary>The partial declaration, e.g. <c>ref partial struct Outer</c> or <c>partial class Order&lt;T&gt;</c>.</summary>
    public string ToPartial() => $"{(Modifier is null ? string.Empty : Modifier + " ")}partial {Keyword} {Name}";
}

/// <summary>An accessor of a member the Entity declares itself, such as <c>get_Total</c> of <c>Total</c>.</summary>
/// <param name="Name">The accessor's name.</param>
/// <param name="Member">The name of the member it belongs to, as a message shows it.</param>
internal sealed record OwnAccessor(string Name, string Member)
{
    /// <summary>
    /// The accessors of the Entity's own properties, indexers and events, also those the compiler declares, such as
    /// those of a record's positional properties. An inherited one, or one that implements an interface member
    /// explicitly, leaves its name free.
    /// </summary>
    public static IEnumerable<OwnAccessor> FindAll(INamedTypeSymbol entity) =>
        entity.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(method => method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove
                && method.ExplicitInterfaceImplementations.IsEmpty
                && method.AssociatedSymbol is not null)
            .Select(method => new OwnAccessor(method.Name, method.AssociatedSymbol!.Name))
            .OrderBy(accessor => accessor.Name, StringComparer.Ordinal);
}

/// <summary>A member the Entity declares itself that is no accessor but has a name like that of one, such as a method <c>get_Id</c>.</summary>
/// <param name="Name">The member's name.</param>
/// <param name="IsMethod">Whether it is a method, which an accessor with other parameters can stand beside.</param>
/// <param name="ParameterTypeKey">The type of the method's parameter, to compare with <see cref="MemberSpec.TypeKey"/>, or <see langword="null"/> when it has none.</param>
internal sealed record AccessorNamedMember(string Name, bool IsMethod, string? ParameterTypeKey)
{
    /// <summary>
    /// The members that could be in the way of an accessor. The compiler ignores a method's type parameters and return
    /// type here. An inherited member leaves its name free.
    /// </summary>
    public static IEnumerable<AccessorNamedMember> FindAll(INamedTypeSymbol entity) =>
        entity.GetMembers()
            .Where(member => member.Name.StartsWith("get_", StringComparison.Ordinal) || member.Name.StartsWith("set_", StringComparison.Ordinal))
            .Select(From)
            .OfType<AccessorNamedMember>()
            .OrderBy(member => member.Name, StringComparer.Ordinal)
            .ThenBy(member => member.ParameterTypeKey, StringComparer.Ordinal);

    /// <summary>Whether the member leaves no room for an accessor of the given name, with a parameter of the given type if it is a setter.</summary>
    public bool Blocks(string accessor, string? parameterTypeKey) => Name == accessor && (!IsMethod || ParameterTypeKey == parameterTypeKey);

    private static AccessorNamedMember? From(ISymbol member) => member switch
    {
        IMethodSymbol { MethodKind: MethodKind.Ordinary, Parameters.Length: 0 } => new(member.Name, IsMethod: true, ParameterTypeKey: null),
        IMethodSymbol { MethodKind: MethodKind.Ordinary, Parameters.Length: 1 } method when method.Parameters[0] is { RefKind: RefKind.None, Type: var type } =>
            new(member.Name, IsMethod: true, TypeNames.ComparisonKey(type)),
        IMethodSymbol => null,
        _ => new(member.Name, IsMethod: false, ParameterTypeKey: null),
    };
}
