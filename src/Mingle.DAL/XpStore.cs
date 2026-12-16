using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>An account's XP (from games and daily questions), and the games it finished since a given moment.</summary>
public sealed record XpRow(int Total, int Games, int PhoneGames)
{
    public static readonly XpRow None = new(0, 0, 0);
}

/// <summary>How often a game was finished. An online game counts once, however many players were in it.</summary>
public sealed record GameCount(string Game, int Online, int Phone, int Players, DateTimeOffset Last);

/// <summary>The games accounts finished, and all the XP they have.</summary>
public interface IXpStore
{
    /// <summary>Each account's XP, counting its games since <paramref name="since"/> (those with bots not); an account without any is left out.</summary>
    Task<Dictionary<Guid, XpRow>> GetAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset since, CancellationToken ct = default);

    Task AddAsync(IEnumerable<GameFinish> finishes, CancellationToken ct = default);

    /// <summary>The games finished since <paramref name="since"/>; one nobody finished is left out, and so are games with bots.</summary>
    Task<List<GameCount>> CountsAsync(DateTimeOffset since, CancellationToken ct = default);
}

public sealed class XpStore(MingleDbContext db) : IXpStore
{
    public async Task<Dictionary<Guid, XpRow>> GetAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset since, CancellationToken ct = default)
    {
        var rows = await db.GameFinishes.AsNoTracking().Where(f => accounts.Contains(f.AccountId)).GroupBy(f => f.AccountId)
            .Select(g => new { g.Key, Row = new XpRow(g.Sum(f => f.Xp), g.Count(f => f.At >= since && !f.Bots), g.Count(f => f.At >= since && !f.Online)) })
            .ToDictionaryAsync(x => x.Key, x => x.Row, ct);
        var daily = await db.DailyAnswers.Where(a => accounts.Contains(a.AccountId)).GroupBy(a => a.AccountId)
            .Select(g => new { g.Key, Xp = g.Sum(a => a.Xp) }).ToListAsync(ct);
        foreach (var d in daily)
        {
            var games = rows.GetValueOrDefault(d.Key) ?? XpRow.None;
            rows[d.Key] = games with { Total = games.Total + d.Xp };
        }
        return rows;
    }

    public Task AddAsync(IEnumerable<GameFinish> finishes, CancellationToken ct = default)
    {
        db.GameFinishes.AddRange(finishes);
        return db.SaveChangesAsync(ct);
    }

    // Every player of an online game has a row of their own, all saved at the same moment.
    // shortcut: two rooms that finish the same game within one second count as one, give a finish its room if that ever matters.
    public Task<List<GameCount>> CountsAsync(DateTimeOffset since, CancellationToken ct = default) =>
        db.Database.SqlQuery<GameCount>($"""
            select game,
                   (count(distinct date_trunc('second', at)) filter (where online))::int as online,
                   (count(*) filter (where not online))::int as phone,
                   count(distinct account_id)::int as players,
                   max(at) as last
            from game_finishes where at >= {since} and not bots group by game
            """).ToListAsync(ct);
}
