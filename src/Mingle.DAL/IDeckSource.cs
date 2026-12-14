using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL;

/// <summary>Where the playable decks come from.</summary>
public interface IDeckSource
{
    /// <param name="players">The accounts that will play: a weekly prize deck is there only when one of them won it.</param>
    Task<ImmutableArray<GameDeck>> GetDecksAsync(IReadOnlyCollection<Guid> players, CancellationToken ct = default);
}

/// <summary>Reads the starter decks, with their cards, options and topics, from the database.</summary>
public sealed class DbDeckSource(MingleDbContext db) : IDeckSource
{
    public async Task<ImmutableArray<GameDeck>> GetDecksAsync(IReadOnlyCollection<Guid> players, CancellationToken ct = default)
    {
        var decks = await db.Decks
            .AsNoTracking()
            .Where(d => d.EditKeyHash == null) // starter decks; user decks are shared by link only
            .Where(d => !db.PrizePairs.Any(p => p.FirstDeckId == d.Id || p.SecondDeckId == d.Id)
                || db.PrizeChoices.Any(c => c.DeckId == d.Id && players.Contains(c.AccountId)))
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Options)
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Topics).ThenInclude(t => t.Topic)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .AsSplitQuery()
            .ToListAsync(ct);

        return [.. decks.Select(DeckMapping.ToGame)];
    }
}
