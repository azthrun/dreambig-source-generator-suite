namespace DreamBig.Entities;

/// <summary>
/// An Entity with an identifier: the Identity Member group. Every <see cref="EntityAttribute">[Entity]</see>
/// implements it unless <see cref="EntityAttribute.UseId"/> is <see langword="false"/> on the Entity, or in the
/// <see cref="EntityDefaultsAttribute">Entity defaults</see> when the Entity does not set it, so code that assigns
/// identifiers can work with every Entity that has this Member group with the same type.
/// </summary>
/// <typeparam name="TId">
/// The type of the identifier: the Entity's <see cref="EntityAttribute.IdType"/>, else
/// <see cref="EntityDefaultsAttribute.IdType"/> from the Entity defaults, else <see cref="Guid"/>.
/// </typeparam>
public interface IHasId<TId>
{
    /// <summary>Gets or sets the identifier of the Entity.</summary>
    TId Id { get; set; }
}
