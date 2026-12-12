namespace Mingle.DAL.Entities;

/// <summary>A locked game or deck an account has unlocked, for good. Table <c>unlocks</c>; one row per account and item.</summary>
public sealed class Unlock
{
    public Guid AccountId { get; set; }
    /// <summary>"game:mafia" or "deck:" and the deck's id; no foreign key, so an unlock outlives what it was for.</summary>
    public string Item { get; set; } = "";
    public DateTimeOffset At { get; set; }
}
