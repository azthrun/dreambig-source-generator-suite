namespace DreamBig.Entities;

/// <summary>
/// An Entity that records who created it and who last updated it: the Actor Member group. Every
/// <see cref="EntityAttribute">[Entity]</see> implements it unless <see cref="EntityAttribute.UseActor"/> is
/// <see langword="false"/> on the Entity, or in the <see cref="EntityDefaultsAttribute">Entity defaults</see> when the
/// Entity does not set it, so one hook that runs when Entities are saved can set the actors of every Entity that has
/// this Member group with the same type.
/// </summary>
/// <typeparam name="TActor">
/// The type that identifies an actor, such as a user name or a user id. An Entity implements
/// <c>IActorStamped&lt;string?&gt;</c> by default, so its actors are <see langword="null"/> until they are set;
/// <see cref="EntityAttribute.ActorType"/>, or <see cref="EntityDefaultsAttribute.ActorType"/> when the Entity does not
/// set it, changes the type, which stays nullable.
/// </typeparam>
public interface IActorStamped<TActor>
{
    /// <summary>Gets or sets who created the Entity.</summary>
    TActor CreatedBy { get; set; }

    /// <summary>Gets or sets who last updated the Entity.</summary>
    TActor UpdatedBy { get; set; }
}
