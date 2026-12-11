namespace DreamBig.Entities;

/// <summary>
/// An Entity with an identifier: the Identity Member group. Every <see cref="EntityAttribute">[Entity]</see>
/// implements it, so code that assigns identifiers can work with any Entity.
/// </summary>
/// <typeparam name="TId">The type of the identifier; <see cref="Guid"/> by default.</typeparam>
public interface IHasId<TId>
{
    /// <summary>Gets or sets the identifier of the Entity.</summary>
    TId Id { get; set; }
}
