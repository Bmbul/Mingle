using Microsoft.EntityFrameworkCore;

namespace Mingle.DAL;

/// <summary>The locked games and decks accounts have unlocked. Every way to unlock (cards played now, others later) ends here.</summary>
public interface IUnlockStore
{
    /// <summary>What any of these accounts has unlocked.</summary>
    Task<HashSet<string>> GetAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default);

    /// <summary>Saves an unlock; one the account already has stays as it is.</summary>
    Task AddAsync(Guid account, string item, DateTimeOffset now, CancellationToken ct = default);
}

public sealed class UnlockStore(MingleDbContext db) : IUnlockStore
{
    public async Task<HashSet<string>> GetAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default) =>
        [.. await db.Unlocks.AsNoTracking().Where(u => accounts.Contains(u.AccountId)).Select(u => u.Item).Distinct().ToListAsync(ct)];

    public Task AddAsync(Guid account, string item, DateTimeOffset now, CancellationToken ct = default) =>
        db.Database.ExecuteSqlAsync($"INSERT INTO unlocks (account_id, item, at) VALUES ({account}, {item}, {now}) ON CONFLICT DO NOTHING", ct);
}
