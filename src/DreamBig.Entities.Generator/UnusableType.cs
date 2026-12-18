using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>Finds the types that no generated member can have, whatever the Entity.</summary>
internal static class UnusableType
{
    /// <summary>
    /// Why a generated member cannot have the type, as a message shows it, or <see langword="null"/> when it can. The
    /// member is a property without <see langword="unsafe"/>, and its type is also the type argument of an interface.
    /// </summary>
    public static string? FindReason(ITypeSymbol type) => type switch
    {
        IDynamicTypeSymbol => "an interface of the Entity cannot use 'dynamic'",
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => Because(type, "a pointer type"),
        IArrayTypeSymbol array => FindReason(array.ElementType),
        { SpecialType: SpecialType.System_Void } => "'void' is not the type of a value",
        INamedTypeSymbol { IsUnboundGenericType: true } => Because(type, "a generic type without its type arguments"),
        INamedTypeSymbol { IsStatic: true } => Because(type, "a static class"),
        INamedTypeSymbol named when IsRefStruct(named) => Because(type, "a ref struct"),
        INamedTypeSymbol named => FindReasonInTypeArguments(named),
        _ => null,
    };

    /// <summary>Looks at the type arguments, also those of the containing types; a containing type itself can be any, such as a static class.</summary>
    private static string? FindReasonInTypeArguments(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            foreach (var (argument, parameter) in current.TypeArguments.Zip(current.TypeParameters, static (argument, parameter) => (argument, parameter)))
            {
                // Some type parameters allow a ref struct, such as that of Action<T>.
                var reason = parameter.AllowsRefLikeType && argument is INamedTypeSymbol named && IsRefStruct(named) && !IsRestricted(named)
                    ? FindReasonInTypeArguments(named)
                    : FindReason(argument);
                if (reason is not null)
                {
                    return reason;
                }
            }
        }

        return null;
    }

    private static bool IsRefStruct(INamedTypeSymbol type) => type.IsRefLikeType || IsRestricted(type);

    /// <summary>The types that can never be a type argument. .NET Framework does not mark them as ref structs.</summary>
    private static bool IsRestricted(INamedTypeSymbol type) =>
        type.SpecialType is SpecialType.System_TypedReference or SpecialType.System_ArgIterator or SpecialType.System_RuntimeArgumentHandle;

    private static string Because(ITypeSymbol type, string kind) => $"'{TypeNames.ForMessage(type)}' is {kind}";
}
