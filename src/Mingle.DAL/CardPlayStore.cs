using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>Seen by <paramref name="By"/> of the asked accounts, the last of them at <paramref name="Last"/>.</summary>
public sealed record CardSeenRow(string CardId, int By, DateTimeOffset Last);

/// <summary>Which cards each account has played, so a game can deal ones the table has not seen yet.</summary>
public sealed class CardPlayStore(MingleDbContext db)
{
    /// <summary>The cards any of <paramref name="accounts"/> played (an account has at most every card once).</summary>
    public async Task<List<CardSeenRow>> SeenAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default)
    {
        if (accounts.Count == 0) return [];
        var ids = accounts.Distinct().ToList();
        return await db.CardPlays.AsNoTracking()
            .Where(p => ids.Contains(p.AccountId))
            .GroupBy(p => p.CardId)
            .Select(g => new CardSeenRow(g.Key, g.Count(), g.Max(p => p.LastPlayedAt)))
            .ToListAsync(ct);
    }

    /// <summary>How many different cards the account has played.</summary>
    public Task<int> CountAsync(Guid account, CancellationToken ct = default) => db.CardPlays.CountAsync(p => p.AccountId == account, ct);

    /// <summary>Everyone in <paramref name="accounts"/> played these cards now.</summary>
    public async Task RecordAsync(IReadOnlyCollection<Guid> accounts, IReadOnlyCollection<string> cardIds, DateTimeOffset now, CancellationToken ct = default)
    {
        var ids = accounts.Distinct().ToList();
        var cards = cardIds.Where(c => c.Length is > 0 and <= 64).Distinct().ToList();
        if (ids.Count == 0 || cards.Count == 0) return;
        var existing = await db.CardPlays.Where(p => ids.Contains(p.AccountId) && cards.Contains(p.CardId))
            .ToDictionaryAsync(p => (p.AccountId, p.CardId), ct);
        foreach (var a in ids)
            foreach (var c in cards)
            {
                if (!existing.TryGetValue((a, c), out var row)) db.CardPlays.Add(row = new CardPlay { AccountId = a, CardId = c });
                row.Times++;
                row.LastPlayedAt = now;
            }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Forgets what this account played: every card is new again.</summary>
    public Task ClearAsync(Guid account, CancellationToken ct = default) =>
        db.CardPlays.Where(p => p.AccountId == account).ExecuteDeleteAsync(ct);
}
