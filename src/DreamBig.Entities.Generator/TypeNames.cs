using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>Writes the types a Consumer names, in settings or in code, the way generated code refers to them.</summary>
internal static class TypeNames
{
    /// <summary>
    /// A type as generated code can refer to it from anywhere, with the nullable annotations inside it, e.g.
    /// <c>global::System.Collections.Generic.List&lt;string?&gt;</c>. Use it through <see cref="Display(ITypeSymbol)"/>.
    /// </summary>
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// The type in <see cref="TypeFormat"/>, except for two things Roslyn does whatever the format. It writes
    /// <see cref="System.IntPtr"/> and <see cref="System.UIntPtr"/> as <c>nint</c> and <c>nuint</c>, which need C# 9, so
    /// they become their full names. It leaves <c>global::</c> out before a missing type in the global namespace, where
    /// another type with that name could take its place, so that is added.
    /// </summary>
    public static string Display(ITypeSymbol type) => Display(type, TypeFormat);

    /// <summary>
    /// The type as <see cref="Display(ITypeSymbol)"/> writes it, but without the nullable annotations of reference types:
    /// types that differ only in those are one type to C#. <c>int?</c> stays <c>int?</c>.
    /// </summary>
    public static string WithoutNullability(ITypeSymbol type) => Display(type, SymbolDisplayFormat.FullyQualifiedFormat);

    private static string Display(ITypeSymbol type, SymbolDisplayFormat format)
    {
        var parts = type.ToDisplayParts(format);
        return string.Concat(parts.Select((part, i) => (part.Kind, part.ToString()) switch
        {
            (SymbolDisplayPartKind.Keyword, "nint") => "global::System.IntPtr",
            (SymbolDisplayPartKind.Keyword, "nuint") => "global::System.UIntPtr",
            var (_, text) when IsMissingGlobalType(part.Symbol) && (i == 0 || parts[i - 1].ToString() != "::") => "global::" + text,
            var (_, text) => text,
        }));
    }

    /// <summary>
    /// The type of a member that a new Entity has no value for yet. The generated members have no initialiser, so a
    /// reference type has to be nullable; a value type has its own default and stays as the Consumer wrote it.
    /// </summary>
    public static string Uninitialised(ITypeSymbol type) => type.IsReferenceType ? Nullable(type) : Display(type);

    /// <summary>The nullable form of a type; a <see cref="System.Nullable{T}"/> already is one.</summary>
    public static string Nullable(ITypeSymbol type)
    {
        var name = Display(type.WithNullableAnnotation(NullableAnnotation.None));
        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? name : name + "?";
    }

    /// <summary>A type as a message shows it. Roslyn writes <c>Nullable&lt;&gt;</c> as <c>T?</c>, which names nothing the Consumer wrote.</summary>
    public static string ForMessage(ITypeSymbol type) =>
        type is INamedTypeSymbol { IsUnboundGenericType: true, OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }
            ? "System.Nullable<>"
            : type.ToDisplayString();

    /// <summary>A type from <see cref="Display(ITypeSymbol)"/> or the other methods here, as a message shows it.</summary>
    public static string ForMessage(string type) => type.Replace("global::", string.Empty);

    /// <summary>
    /// What tells whether two types are the same. It leaves out what an attribute in a referenced assembly does not have:
    /// the nullable annotations of reference types and the names of tuple elements. C# ignores those in a signature too,
    /// and so does this, as well as the difference between <c>object</c> and <c>dynamic</c>. <c>List&lt;int?&gt;</c> and
    /// <c>List&lt;int&gt;</c> stay different types.
    /// </summary>
    public static string ComparisonKey(ITypeSymbol type) => DocumentationCommentId.CreateReferenceId(type);

    /// <summary>The <see cref="ComparisonKey"/> for a member that is always nullable, where <c>int</c> and <c>int?</c> give the same type.</summary>
    public static string NullableComparisonKey(ITypeSymbol type) =>
        ComparisonKey(type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type);

    /// <summary>The <see cref="ComparisonKey"/> of the nullable form of a value type, from that of the type itself.</summary>
    public static string KeyOfNullable(string comparisonKey) => $"System.Nullable{{{comparisonKey}}}";

    /// <summary>Whether a reference type in the type says if it can be null, which none does in code without nullable annotations.</summary>
    public static bool HasNullability(ITypeSymbol type) =>
        (type.IsReferenceType && type.NullableAnnotation != NullableAnnotation.None)
        || type switch
        {
            IArrayTypeSymbol array => HasNullability(array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Any(HasNullability) || (named.ContainingType is { } containing && HasNullability(containing)),
            _ => false,
        };

    /// <summary>Whether the type is, or is built from, a type that does not exist, e.g. <c>List&lt;Missing[]&gt;</c>.</summary>
    public static bool HasMissingType(ITypeSymbol type) => FindMissing(type).Any();

    /// <summary>
    /// The types that do not exist in the type, or <see langword="null"/> when there are none, to compare with those of
    /// another type. Each is only its simple name and number of type parameters: one that is found through a
    /// <c>using</c> does not have its namespace.
    /// </summary>
    public static string? MissingTypes(ITypeSymbol type) =>
        string.Join(",", FindMissing(type)) is { Length: > 0 } missing ? missing : null;

    /// <summary>The type itself and those it is built from: array elements, type arguments, containing types, what a pointer points at, and the parameter and return types of a function pointer.</summary>
    public static IEnumerable<INamedTypeSymbol> NamedTypesIn(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => NamedTypesIn(array.ElementType),
        IPointerTypeSymbol pointer => NamedTypesIn(pointer.PointedAtType),
        IFunctionPointerTypeSymbol { Signature: var signature } => signature.Parameters.Select(parameter => parameter.Type).Prepend(signature.ReturnType).SelectMany(NamedTypesIn),
        INamedTypeSymbol named => new[] { named }

            // The omitted type arguments of List<> are error types, but nothing is missing.
            .Concat(named.IsUnboundGenericType ? [] : named.TypeArguments.SelectMany(NamedTypesIn))
            .Concat(named is { TypeKind: not TypeKind.Error, ContainingType: { } containing } ? NamedTypesIn(containing) : []),
        _ => [],
    };

    private static IEnumerable<string> FindMissing(ITypeSymbol type) =>
        NamedTypesIn(type).Where(named => named.TypeKind == TypeKind.Error).Select(missing => $"{missing.Name}`{missing.Arity}");

    private static bool IsMissingGlobalType(ISymbol? symbol) =>
        symbol is INamedTypeSymbol { TypeKind: TypeKind.Error, ContainingType: null, ContainingNamespace.IsGlobalNamespace: true };
}
