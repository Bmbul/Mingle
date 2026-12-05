namespace Mingle.DAL.Entities;

/// <summary>A card an account has played: how often and when last. Table <c>card_plays</c>; one row per account and card.</summary>
public sealed class CardPlay
{
    public Guid AccountId { get; set; }
    /// <summary>The engine's card id; no foreign key, so a deleted deck leaves its history quietly behind.</summary>
    public string CardId { get; set; } = "";
    public int Times { get; set; }
    public DateTimeOffset LastPlayedAt { get; set; }
}
