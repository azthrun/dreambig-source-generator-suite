namespace DreamBig.Entities;

/// <summary>
/// An Entity that records who deleted it. An <see cref="EntityAttribute">[Entity]</see> implements it when it has both
/// the Soft delete and the Actor Member group (<see cref="EntityAttribute.UseSoftDelete"/> and
/// <see cref="EntityAttribute.UseActor"/>), so one hook that runs when Entities are saved can set who deleted every such
/// Entity with the same type. Whether and when it was deleted is in <see cref="ISoftDeletable{TTimestamp}"/>, which an
/// Entity without the Actor Member group implements on its own.
/// </summary>
/// <typeparam name="TActor">
/// The type that identifies an actor, the same as in <see cref="IActorStamped{TActor}"/>: <c>string?</c> by default, or
/// the nullable form of <see cref="EntityAttribute.ActorType"/>, or of <see cref="EntityDefaultsAttribute.ActorType"/>
/// when the Entity does not set it.
/// </typeparam>
public interface IDeletionActorStamped<TActor>
{
    /// <summary>Gets or sets who deleted the Entity.</summary>
    TActor DeletedBy { get; set; }
}
