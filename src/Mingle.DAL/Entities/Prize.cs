namespace Mingle.DAL.Entities;

/// <summary>
/// Two new starter decks to win: a player who plays enough days in a week chooses one. A pair is there from its Monday
/// until the next pair's. Its decks are in nobody's game but their winners'. Table <c>prize_pairs</c>.
/// </summary>
public sealed class PrizePair
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    /// <summary>A Monday (Armenian time).</summary>
    public DateOnly StartsOn { get; set; }
    public Guid FirstDeckId { get; set; }
    public Guid SecondDeckId { get; set; }
}

/// <summary>The deck an account chose from a pair. Table <c>prize_choices</c>; one per pair and account.</summary>
public sealed class PrizeChoice
{
    public Guid PairId { get; set; }
    public Guid AccountId { get; set; }
    public Guid DeckId { get; set; }
    public DateTimeOffset At { get; set; }
}
