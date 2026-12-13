namespace DreamBig.Entities;

/// <summary>
/// An Entity that is marked as deleted instead of being removed: the Soft delete Member group. An
/// <see cref="EntityAttribute">[Entity]</see> implements it when <see cref="EntityAttribute.UseSoftDelete"/> is
/// <see langword="true"/> on the Entity, or in the <see cref="EntityDefaultsAttribute">Entity defaults</see> when the
/// Entity does not set it, so one hook that runs when Entities are saved can mark every Entity that has this Member
/// group with the same type. Who deleted it is in <see cref="IDeletionActorStamped{TActor}"/>.
/// </summary>
/// <typeparam name="TTimestamp">
/// The type of the timestamp: the Entity's <see cref="EntityAttribute.TimestampType"/>, else
/// <see cref="EntityDefaultsAttribute.TimestampType"/> from the Entity defaults, else <see cref="DateTimeOffset"/>. It
/// does not matter whether the Entity has the Timestamps Member group.
/// </typeparam>
public interface ISoftDeletable<TTimestamp>
    where TTimestamp : struct
{
    /// <summary>Gets or sets whether the Entity is deleted.</summary>
    bool IsDeleted { get; set; }

    /// <summary>Gets or sets when the Entity was deleted, or <see langword="null"/> if it is not deleted.</summary>
    TTimestamp? DeletedAt { get; set; }
}
