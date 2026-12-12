using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DreamBig.Entities.Generator;

/// <summary>
/// The effective settings of one Entity, kept as data in the pipeline model: the type of each Member group's members
/// as the generated code writes it, or <see langword="null"/> when the Entity opts out of the group.
/// </summary>
/// <param name="IdType">The type of <c>Id</c>.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>; <c>UpdatedAt</c> is the nullable form of it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c> and <c>UpdatedBy</c>, already nullable.</param>
internal sealed record EntitySettings(string? IdType, string? TimestampType, string? ActorType)
{
    // The names of the [Entity] arguments, which the generator cannot take from the attribute: it does not reference
    // the attributes library.
    private const string UseIdSetting = "UseId";
    private const string UseTimestampsSetting = "UseTimestamps";
    private const string UseActorSetting = "UseActor";
    private const string IdTypeSetting = "IdType";
    private const string TimestampTypeSetting = "TimestampType";
    private const string ActorTypeSetting = "ActorType";

    /// <summary>
    /// A type as generated code can refer to it from anywhere, with the nullable annotations inside it, e.g.
    /// <c>global::System.Collections.Generic.List&lt;string?&gt;</c>. Use it through <see cref="Display"/>.
    /// </summary>
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static EntitySettings From(AttributeData attribute)
    {
        // A new Entity has no Id yet and the generated members have no initialiser, so an Id of a reference type has
        // to be nullable. A value type has its own default and stays as the Consumer wrote it.
        var id = Argument(attribute, IdTypeSetting) is ITypeSymbol idType
            ? idType.IsReferenceType ? Nullable(idType) : Display(idType)
            : "global::System.Guid";
        var timestamp = Argument(attribute, TimestampTypeSetting) is ITypeSymbol timestampType
            ? Display(timestampType)
            : "global::System.DateTimeOffset";
        var actor = Argument(attribute, ActorTypeSetting) is ITypeSymbol actorType ? Nullable(actorType) : "string?";

        return new(
            IsOn(attribute, UseIdSetting) ? id : null,
            IsOn(attribute, UseTimestampsSetting) ? timestamp : null,
            IsOn(attribute, UseActorSetting) ? actor : null);
    }

    /// <summary>
    /// The problem with the Entity's <c>TimestampType</c>, on that argument, or <see langword="null"/> when there is
    /// none. It is reported even when the Entity opts out of Timestamps, since the setting is wrong either way.
    /// </summary>
    public static EntityProblem? TimestampTypeProblem(AttributeData attribute, string entityName, CancellationToken cancellationToken)
    {
        if (Find(attribute, TimestampTypeSetting) is not { } timestampType || IsTimestamp(timestampType.Value as ITypeSymbol))
        {
            return null;
        }

        var syntax = (AttributeSyntax)attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken);
        var argument = syntax.ArgumentList!.Arguments.First(argument => argument.NameEquals?.Name.Identifier.ValueText == TimestampTypeSetting);
        var typeName = (timestampType.Value as ITypeSymbol)?.ToDisplayString() ?? "null";
        return new(Diagnostics.UnsupportedTimestampType, argument.GetLocation(), entityName, typeName);
    }

    private static bool IsTimestamp(ITypeSymbol? type) =>
        type is { SpecialType: SpecialType.System_DateTime }
            or { Name: "DateTimeOffset", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>
    /// The type in <see cref="TypeFormat"/>, except that <c>nint</c> and <c>nuint</c> become their full names: they need
    /// C# 9, and Roslyn writes <see cref="System.IntPtr"/> and <see cref="System.UIntPtr"/> that way whatever the format.
    /// </summary>
    private static string Display(ITypeSymbol type) =>
        string.Concat(type.ToDisplayParts(TypeFormat).Select(part => (part.Kind, part.ToString()) switch
        {
            (SymbolDisplayPartKind.Keyword, "nint") => "global::System.IntPtr",
            (SymbolDisplayPartKind.Keyword, "nuint") => "global::System.UIntPtr",
            var (_, text) => text,
        }));

    /// <summary>The nullable form of a type; a <see cref="System.Nullable{T}"/> already is one.</summary>
    private static string Nullable(ITypeSymbol type)
    {
        var name = Display(type.WithNullableAnnotation(NullableAnnotation.None));
        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? name : name + "?";
    }

    /// <summary>The value of an opt-out flag: on unless the Consumer sets it to <see langword="false"/>.</summary>
    private static bool IsOn(AttributeData attribute, string name) => Argument(attribute, name) is not false;

    /// <summary>
    /// The value of a named argument, or <see langword="null"/> when it is not set. An argument that does not compile
    /// counts as not set, so the Consumer sees only the compiler's own error for it.
    /// </summary>
    private static object? Argument(AttributeData attribute, string name) => Find(attribute, name)?.Value;

    private static TypedConstant? Find(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name
                && argument.Value.Kind != TypedConstantKind.Error
                && !(argument.Value.Value is ITypeSymbol type && HasMissingType(type)))
            {
                return argument.Value;
            }
        }

        return null;
    }

    /// <summary>Whether the type is, or is built from, a type that does not exist, e.g. <c>List&lt;Missing[]&gt;</c>.</summary>
    private static bool HasMissingType(ITypeSymbol type) => type switch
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
