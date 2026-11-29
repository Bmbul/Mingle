namespace Mingle.DAL.Entities;

/// <summary>
/// One canonical card. Decks reference it, so likes and stats gather in one place. Table: <c>cards</c>.
/// </summary>
public sealed class Card
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public short KindId { get; set; }
    public CardKind Kind { get; set; } = null!;

    public int Depth { get; set; }

    /// <summary>The question in each language; a null language means the card is not translated into it.</summary>
    public LocalizedText Text { get; set; } = new();

    public CardSource Source { get; set; } = CardSource.Curated;
    public Guid? ForkedFromId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>The admin's verdict on the card; null until someone has looked at it. Removed cards are not played.</summary>
    public CardReview? Review { get; set; }

    /// <summary>What the admin noted: what to improve, which language is wrong.</summary>
    public string? ReviewNote { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public List<CardOption> Options { get; set; } = [];
    public List<CardTopic> Topics { get; set; } = [];
}

/// <summary>Where a card came from.</summary>
public enum CardSource { Curated, Ai, User }

/// <summary>
/// The admin panel's tags. Good, Improve and Language are only notes for the admin; Remove takes the card out of
/// every game at once (it stays in the database and comes back when the tag changes).
/// </summary>
public enum CardReview { Good, Improve, Language, Remove }
