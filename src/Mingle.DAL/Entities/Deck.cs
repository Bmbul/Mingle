namespace Mingle.DAL.Entities;

/// <summary>
/// A named set of cards. Table: <c>decks</c>. Starter decks have no edit key; a deck made in the
/// editor stores the SHA-256 hash of its edit key, which only the device that made it holds.
/// </summary>
public sealed class Deck
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public LocalizedText Name { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Hex SHA-256 of the edit key; null for starter decks, which nobody can edit online.</summary>
    public string? EditKeyHash { get; set; }

    public bool IsUserDeck => EditKeyHash is not null;

    /// <summary>The account the deck belongs to, if any: its owner can edit it from any phone, without the edit key.</summary>
    public Guid? OwnerId { get; set; }

    /// <summary>When the owner shared it with everyone; null while it is only theirs (and whoever has the link).</summary>
    public DateTimeOffset? SharedAt { get; set; }

    /// <summary>The admin took it off the shared list. It stays so even if the owner shares it again.</summary>
    public bool Hidden { get; set; }

    public List<DeckCard> Cards { get; set; } = [];
}
