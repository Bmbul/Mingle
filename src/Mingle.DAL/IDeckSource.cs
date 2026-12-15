using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL;

/// <summary>Where the playable decks come from.</summary>
public interface IDeckSource
{
    /// <param name="players">The accounts that will play: a weekly prize deck is there only when one of them won it.</param>
    Task<ImmutableArray<GameDeck>> GetDecksAsync(IReadOnlyCollection<Guid> players, CancellationToken ct = default);
}

/// <summary>Reads the starter decks, with their cards, options and topics, from the cache or else the database.</summary>
/// <param name="cache">Null reads the database every time (tests).</param>
public sealed class DbDeckSource(MingleDbContext db, HybridCache? cache = null) : IDeckSource
{
    public async Task<ImmutableArray<GameDeck>> GetDecksAsync(IReadOnlyCollection<Guid> players, CancellationToken ct = default)
    {
        var all = await StarterDeckSet.GetAsync(db, cache, ct);
        if (all.Prizes.Count == 0) return all.Decks;
        // Who won what changes with every choice, so it is asked each time; it is one small query.
        var won = players.Count == 0 ? [] : await db.PrizeChoices.AsNoTracking()
            .Where(c => players.Contains(c.AccountId)).Select(c => c.DeckId.ToString())
            .Union(db.Purchases.Where(p => players.Contains(p.AccountId)).Select(p => p.ItemId.ToString())).ToListAsync(ct);
        return [.. all.Decks.Where(d => !all.Prizes.Contains(d.Id) || won.Contains(d.Id))];
    }
}
