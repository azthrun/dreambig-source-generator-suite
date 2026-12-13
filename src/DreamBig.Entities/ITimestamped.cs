namespace DreamBig.Entities;

/// <summary>
/// An Entity that records when it was created and when it was last updated: the Timestamps Member group. Every
/// <see cref="EntityAttribute">[Entity]</see> implements it unless
/// <see cref="EntityAttribute.UseTimestamps"/> is <see langword="false"/>, on the Entity or in the
/// <see cref="EntityDefaultsAttribute">Entity defaults</see>, so one hook that runs when Entities are saved can set the timestamps of every
/// Entity that has this Member group with the same type.
/// </summary>
/// <typeparam name="TTimestamp">
/// The type of the timestamps; <see cref="DateTimeOffset"/> by default, or the Entity's
/// <see cref="EntityAttribute.TimestampType"/>.
/// </typeparam>
public interface ITimestamped<TTimestamp>
    where TTimestamp : struct
{
    /// <summary>Gets or sets when the Entity was created.</summary>
    TTimestamp CreatedAt { get; set; }

    /// <summary>Gets or sets when the Entity was last updated, or <see langword="null"/> if it never was.</summary>
    TTimestamp? UpdatedAt { get; set; }
}
