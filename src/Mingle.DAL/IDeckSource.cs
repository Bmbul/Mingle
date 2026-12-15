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
        var all = cache is null ? await LoadAsync(ct) : await cache.GetOrCreateAsync(StarterDeckSet.Key, LoadAsync, cancellationToken: ct);
        if (all.Prizes.Count == 0) return all.Decks;
        // Who won what changes with every choice, so it is asked each time; it is one small query.
        var won = players.Count == 0 ? [] : await db.PrizeChoices.AsNoTracking()
            .Where(c => players.Contains(c.AccountId)).Select(c => c.DeckId.ToString()).ToListAsync(ct);
        return [.. all.Decks.Where(d => !all.Prizes.Contains(d.Id) || won.Contains(d.Id))];
    }

    private async ValueTask<StarterDeckSet> LoadAsync(CancellationToken ct)
    {
        var decks = await db.Decks
            .AsNoTracking()
            .Where(d => d.EditKeyHash == null) // starter decks; user decks are shared by link only
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Options)
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Topics).ThenInclude(t => t.Topic)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .AsSplitQuery()
            .ToListAsync(ct);
        var prizes = await db.PrizePairs.AsNoTracking().Select(p => new[] { p.FirstDeckId, p.SecondDeckId }).ToListAsync(ct);
        return new([.. decks.Select(DeckMapping.ToGame)], [.. prizes.SelectMany(p => p).Select(id => id.ToString())]);
    }
}
