using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>Writes the types a Consumer names, in settings or in code, the way generated code refers to them.</summary>
internal static class TypeNames
{
    /// <summary>
    /// A type as generated code can refer to it from anywhere, with the nullable annotations inside it, e.g.
    /// <c>global::System.Collections.Generic.List&lt;string?&gt;</c>. Use it through <see cref="Display"/>.
    /// </summary>
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// The type in <see cref="TypeFormat"/>, except that <c>nint</c> and <c>nuint</c> become their full names: they need
    /// C# 9, and Roslyn writes <see cref="System.IntPtr"/> and <see cref="System.UIntPtr"/> that way whatever the format.
    /// </summary>
    public static string Display(ITypeSymbol type) =>
        string.Concat(type.ToDisplayParts(TypeFormat).Select(part => (part.Kind, part.ToString()) switch
        {
            (SymbolDisplayPartKind.Keyword, "nint") => "global::System.IntPtr",
            (SymbolDisplayPartKind.Keyword, "nuint") => "global::System.UIntPtr",
            var (_, text) => text,
        }));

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

    /// <summary>A type from <see cref="Display"/> or the other methods here, as a message shows it.</summary>
    public static string ForMessage(string type) => type.Replace("global::", string.Empty);

    /// <summary>
    /// Whether two types written by this class are the same, whatever the nullable annotations inside them: an
    /// attribute in a referenced assembly does not have those, so <c>List&lt;string?&gt;</c> is <c>List&lt;string&gt;</c> there.
    /// </summary>
    public static bool AreSame(string type, string other) =>
        type.EndsWith("?", StringComparison.Ordinal) == other.EndsWith("?", StringComparison.Ordinal)
        && type.Replace("?", string.Empty) == other.Replace("?", string.Empty);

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
}
