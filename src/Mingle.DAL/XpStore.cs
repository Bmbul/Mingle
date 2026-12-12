using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>An account's XP, and the games it finished since a given moment.</summary>
public sealed record XpRow(int Total, int Games, int PhoneGames)
{
    public static readonly XpRow None = new(0, 0, 0);
}

/// <summary>The games accounts finished and the XP they gave.</summary>
public interface IXpStore
{
    /// <summary>Each account's XP, counting its games since <paramref name="since"/>; an account without any is left out.</summary>
    Task<Dictionary<Guid, XpRow>> GetAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset since, CancellationToken ct = default);

    Task AddAsync(IEnumerable<GameFinish> finishes, CancellationToken ct = default);
}

public sealed class XpStore(MingleDbContext db) : IXpStore
{
    public Task<Dictionary<Guid, XpRow>> GetAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset since, CancellationToken ct = default) =>
        db.GameFinishes.AsNoTracking().Where(f => accounts.Contains(f.AccountId)).GroupBy(f => f.AccountId)
            .Select(g => new { g.Key, Row = new XpRow(g.Sum(f => f.Xp), g.Count(f => f.At >= since), g.Count(f => f.At >= since && !f.Online)) })
            .ToDictionaryAsync(x => x.Key, x => x.Row, ct);

    public Task AddAsync(IEnumerable<GameFinish> finishes, CancellationToken ct = default)
    {
        db.GameFinishes.AddRange(finishes);
        return db.SaveChangesAsync(ct);
    }
}
