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

    /// <summary>A type from <see cref="Display(ITypeSymbol)"/> or the other methods here, as a message shows it.</summary>
    public static string ForMessage(string type) => type.Replace("global::", string.Empty);

    /// <summary>
    /// What tells whether two types are the same. It leaves out what an attribute in a referenced assembly does not have:
    /// the nullable annotations of reference types and the names of tuple elements. <c>List&lt;int?&gt;</c> and
    /// <c>List&lt;int&gt;</c> stay different types.
    /// </summary>
    public static string ComparisonKey(ITypeSymbol type) => DocumentationCommentId.CreateReferenceId(type);

    /// <summary>The <see cref="ComparisonKey"/> for a member that is always nullable, where <c>int</c> and <c>int?</c> give the same type.</summary>
    public static string NullableComparisonKey(ITypeSymbol type) =>
        ComparisonKey(type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type);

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
    public static bool HasMissingType(ITypeSymbol type) => type switch
    {
        { TypeKind: TypeKind.Error } => true,
        IArrayTypeSymbol array => HasMissingType(array.ElementType),
        IPointerTypeSymbol pointer => HasMissingType(pointer.PointedAtType),

        // The omitted type arguments of List<> are error types too, but nothing is missing.
        INamedTypeSymbol { IsUnboundGenericType: false } named =>
            named.TypeArguments.Any(HasMissingType) || (named.ContainingType is { } containing && HasMissingType(containing)),
        _ => false,
    };

    private static bool IsMissingGlobalType(ISymbol? symbol) =>
        symbol is INamedTypeSymbol { TypeKind: TypeKind.Error, ContainingType: null, ContainingNamespace.IsGlobalNamespace: true };
}
