namespace DreamBig.Entities;

/// <summary>
/// Who can set the generated members of an Entity directly: the choices for <see cref="EntityAttribute.SetterAccess"/>.
/// Reading them is always public.
/// </summary>
/// <remarks>
/// The choice limits only code that sets a member on the Entity itself. The interfaces of the Member groups, such as
/// <see cref="IHasId{TId}"/>, can always set it, so one hook that runs when Entities are saved works with every choice.
/// </remarks>
public enum SetterAccess
{
    /// <summary>Any code can set the members: <c>{ get; set; }</c>.</summary>
    Public = 0,

    /// <summary>
    /// Only the Entity and its subclasses can set the members: <c>{ get; protected set; }</c>. On a
    /// <see langword="sealed"/> Entity, which has no subclasses, the setter is private.
    /// </summary>
    Protected = 1,

    /// <summary>Only the Entity itself can set the members: <c>{ get; private set; }</c>.</summary>
    Private = 2,

    /// <summary>
    /// Any code can set the members while it creates the Entity, in an object initializer or a constructor, and not
    /// afterwards: <c>{ get; init; }</c>. Needs C# 9 and the type
    /// <c>System.Runtime.CompilerServices.IsExternalInit</c>, which .NET 5 and later have; without them it is an error
    /// (DBENT007).
    /// </summary>
    Init = 3,
}
