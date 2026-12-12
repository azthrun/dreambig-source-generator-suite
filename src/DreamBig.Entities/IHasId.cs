namespace DreamBig.Entities;

/// <summary>
/// An Entity with an identifier: the Identity Member group. Every <see cref="EntityAttribute">[Entity]</see>
/// implements it unless it sets <see cref="EntityAttribute.UseId"/> to <see langword="false"/>, so code that assigns
/// identifiers can work with every Entity that has this Member group with the same type.
/// </summary>
/// <typeparam name="TId">The type of the identifier; <see cref="Guid"/> by default, or the Entity's <see cref="EntityAttribute.IdType"/>.</typeparam>
public interface IHasId<TId>
{
    /// <summary>Gets or sets the identifier of the Entity.</summary>
    TId Id { get; set; }
}
