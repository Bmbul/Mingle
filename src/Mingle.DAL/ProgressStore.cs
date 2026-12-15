using Microsoft.EntityFrameworkCore;

namespace Mingle.DAL;

/// <summary>What badges are given for.</summary>
/// <param name="NightGames">Finished between midnight and five in the morning.</param>
/// <param name="People">Different accounts they finished an online game with.</param>
/// <param name="Closest">Online games finished with the one person they played most with.</param>
/// <param name="Likes">On all the decks they share.</param>
public sealed record ProgressCounts(int Games, int DifferentGames, int NightGames, int People, int Closest, int SharedDecks, int Likes);

/// <summary>What an account has done so far, from the games it finished, its daily answers and its shared decks.</summary>
public sealed class ProgressStore(MingleDbContext db)
{
    /// <summary>The days (Armenian time) with a finished game or an answered daily question.</summary>
    public Task<List<DateOnly>> DaysAsync(Guid account, CancellationToken ct = default) =>
        db.Database.SqlQuery<DateOnly>($"""
            SELECT DISTINCT (at AT TIME ZONE 'UTC' + {MingleDay.Armenia})::date AS "Value" FROM game_finishes WHERE account_id = {account}
            UNION SELECT day FROM daily_answers WHERE account_id = {account}
            """).ToListAsync(ct);

    // Every player of an online game has a row saved at the same moment, so the moment says who played together.
    public Task<ProgressCounts> CountsAsync(Guid account, CancellationToken ct = default) =>
        db.Database.SqlQuery<ProgressCounts>($"""
            SELECT count(*)::int AS games,
                   count(DISTINCT game)::int AS different_games,
                   (count(*) FILTER (WHERE extract(hour FROM at AT TIME ZONE 'UTC' + {MingleDay.Armenia}) < 5))::int AS night_games,
                   (SELECT count(DISTINCT o.account_id)::int FROM game_finishes m JOIN game_finishes o ON o.at = m.at AND o.game = m.game AND o.online
                     WHERE m.account_id = {account} AND m.online AND o.account_id <> {account}) AS people,
                   (SELECT coalesce(max(n), 0)::int FROM (SELECT count(*) AS n FROM game_finishes m JOIN game_finishes o ON o.at = m.at AND o.game = m.game AND o.online
                     WHERE m.account_id = {account} AND m.online AND o.account_id <> {account} GROUP BY o.account_id) with_one) AS closest,
                   (SELECT count(*)::int FROM decks WHERE owner_id = {account} AND shared_at IS NOT NULL AND NOT hidden) AS shared_decks,
                   (SELECT count(*)::int FROM deck_likes l JOIN decks d ON d.id = l.deck_id WHERE d.owner_id = {account}) AS likes
            FROM game_finishes WHERE account_id = {account}
            """).SingleAsync(ct);

    /// <summary>Whoever finished an online game with this account, the most recent first.</summary>
    public Task<List<Guid>> PlayedWithAsync(Guid me, CancellationToken ct = default) =>
        (from m in db.GameFinishes
         where m.AccountId == me && m.Online
         join o in db.GameFinishes on new { m.At, m.Game } equals new { o.At, o.Game }
         where o.Online && o.AccountId != me
         group m.At by o.AccountId into last
         orderby last.Max() descending
         select last.Key).Take(200).ToListAsync(ct);

    /// <summary>How many online games both finished together.</summary>
    public Task<int> TogetherAsync(Guid one, Guid other, CancellationToken ct = default) =>
        db.GameFinishes.CountAsync(a => a.AccountId == one && a.Online && db.GameFinishes.Any(b => b.AccountId == other && b.Online && b.At == a.At && b.Game == a.Game), ct);
}
