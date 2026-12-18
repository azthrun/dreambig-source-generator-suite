namespace DreamBig.Entities;

/// <summary>
/// An Entity with a value that changes every time it is saved, so that a save based on outdated data can be detected:
/// the Concurrency token Member group. An <see cref="EntityAttribute">[Entity]</see> implements it when
/// <see cref="EntityAttribute.UseConcurrencyToken"/> is <see langword="true"/> on the Entity, or in the
/// <see cref="EntityDefaultsAttribute">Entity defaults</see> when the Entity does not set it, so one piece of code can
/// read or set the token of every Entity that has this Member group with the same type.
/// </summary>
/// <typeparam name="TToken">
/// The type of the token. An Entity implements <c>IHasConcurrencyToken&lt;byte[]?&gt;</c> by default, so its token is
/// <see langword="null"/> until it is set; <see cref="EntityAttribute.ConcurrencyTokenType"/>, or
/// <see cref="EntityDefaultsAttribute.ConcurrencyTokenType"/> when the Entity does not set it, changes the type.
/// </typeparam>
public interface IHasConcurrencyToken<TToken>
{
    /// <summary>
    /// Gets or sets the Concurrency token of the Entity. The Entity's own member is called <c>RowVersion</c>, unless
    /// <see cref="EntityAttribute.ConcurrencyTokenName"/>, or <see cref="EntityDefaultsAttribute.ConcurrencyTokenName"/>
    /// when the Entity does not set it, renames it.
    /// </summary>
    TToken ConcurrencyToken { get; set; }
}
