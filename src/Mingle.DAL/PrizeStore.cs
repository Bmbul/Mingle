using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>A pair for the admin, with how many accounts chose each of its decks.</summary>
public sealed record PrizePairRow(PrizePair Pair, int First, int Second);

/// <summary>The weekly prize: pairs of decks to win, and who chose which.</summary>
/// <param name="cache">Keeps the pairs, and (with the starter decks) which decks are prizes; adding or deleting a pair clears both. Null in tests.</param>
public sealed class PrizeStore(MingleDbContext db, HybridCache? cache = null)
{
    public const string PairsKey = "prize-pairs";

    /// <summary>Every pair, the oldest first.</summary>
    public async Task<List<PrizePair>> PairsAsync(CancellationToken ct = default)
    {
        return cache is null ? await LoadAsync(ct) : await cache.GetOrCreateAsync(PairsKey, async c => await LoadAsync(c), cancellationToken: ct);
        Task<List<PrizePair>> LoadAsync(CancellationToken c) => db.PrizePairs.AsNoTracking().OrderBy(p => p.StartsOn).ToListAsync(c);
    }

    /// <summary>What this account chose, by pair.</summary>
    public Task<Dictionary<Guid, Guid>> ChoicesAsync(Guid account, CancellationToken ct = default) =>
        db.PrizeChoices.Where(c => c.AccountId == account).ToDictionaryAsync(c => c.PairId, c => c.DeckId, ct);

    /// <summary>The prize decks this account has: chosen from a pair or bought in the shop.</summary>
    public async Task<HashSet<Guid>> OwnedDecksAsync(Guid account, CancellationToken ct = default) =>
        [.. await db.PrizeChoices.Where(c => c.AccountId == account).Select(c => c.DeckId)
            .Union(db.Purchases.Where(p => p.AccountId == account && db.PrizePairs.Any(x => x.FirstDeckId == p.ItemId || x.SecondDeckId == p.ItemId)).Select(p => p.ItemId))
            .ToListAsync(ct)];

    /// <summary>The days (Armenian time) since <paramref name="from"/> on which this account finished a game.</summary>
    public Task<List<DateOnly>> GameDaysAsync(Guid account, DateOnly from, CancellationToken ct = default) =>
        db.Database.SqlQuery<DateOnly>($"""
            SELECT DISTINCT (at AT TIME ZONE 'UTC' + {MingleDay.Armenia})::date AS "Value" FROM game_finishes
            WHERE account_id = {account} AND at >= {MingleDay.Start(from)} AND NOT bots
            """).ToListAsync(ct);

    /// <summary>Saves a choice; a second one from the same pair changes nothing.</summary>
    public Task ChooseAsync(Guid pair, Guid account, Guid deck, DateTimeOffset now, CancellationToken ct = default) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO prize_choices (pair_id, account_id, deck_id, at) VALUES ({pair}, {account}, {deck}, {now}) ON CONFLICT DO NOTHING
            """, ct);

    // ── Admin ──

    /// <summary>Every pair, the newest first.</summary>
    public async Task<List<PrizePairRow>> AllAsync(CancellationToken ct = default) =>
        [.. (await db.PrizePairs.AsNoTracking().OrderByDescending(p => p.StartsOn).Select(p => new
        {
            Pair = p,
            First = db.PrizeChoices.Count(c => c.PairId == p.Id && c.DeckId == p.FirstDeckId),
            Second = db.PrizeChoices.Count(c => c.PairId == p.Id && c.DeckId == p.SecondDeckId),
        }).ToListAsync(ct)).Select(r => new PrizePairRow(r.Pair, r.First, r.Second))];

    public Task<bool> IsPrizeAsync(Guid deck, CancellationToken ct = default) =>
        db.PrizePairs.AnyAsync(p => p.FirstDeckId == deck || p.SecondDeckId == deck, ct);

    /// <summary>Adds a pair; returns what is wrong with it, or null when it is saved.</summary>
    public async Task<string?> AddAsync(PrizePair pair, CancellationToken ct = default)
    {
        if (pair.FirstDeckId == pair.SecondDeckId) return "Pick two different decks.";
        if (await db.Decks.CountAsync(d => (d.Id == pair.FirstDeckId || d.Id == pair.SecondDeckId) && d.EditKeyHash == null, ct) != 2) return "One of these decks is gone.";
        if (await IsPrizeAsync(pair.FirstDeckId, ct) || await IsPrizeAsync(pair.SecondDeckId, ct)) return "One of these decks is already a prize.";
        if (await db.PrizePairs.AnyAsync(p => p.StartsOn == pair.StartsOn, ct)) return "Another pair starts that week.";
        db.PrizePairs.Add(pair);
        await db.SaveChangesAsync(ct);
        await ChangedAsync(ct);
        return null;
    }

    /// <summary>Deletes a pair that has not started by <paramref name="today"/>, which opens its decks to everyone; false for the others.</summary>
    public async Task<bool> DeleteAsync(Guid id, DateOnly today, CancellationToken ct = default)
    {
        if (await db.PrizePairs.Where(p => p.Id == id && p.StartsOn > today).ExecuteDeleteAsync(ct) != 1) return false;
        await ChangedAsync(ct);
        return true;
    }

    private ValueTask ChangedAsync(CancellationToken ct) => cache?.RemoveAsync([StarterDeckSet.Key, PairsKey], ct) ?? ValueTask.CompletedTask;
}
