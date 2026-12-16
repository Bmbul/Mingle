using Microsoft.EntityFrameworkCore;

namespace Mingle.DAL;

/// <summary>What badges are given for.</summary>
/// <param name="NightGames">Finished between midnight and five in the morning.</param>
/// <param name="People">Different accounts they finished an online game with.</param>
/// <param name="Closest">Online games finished with the one person they played most with.</param>
/// <param name="Likes">On all the decks they share.</param>
/// <param name="Cards">Different cards they played.</param>
/// <summary>A place on a leaderboard; every account has its own, starting at 1.</summary>
public sealed record LeaderPlace(Guid Id, string Name, int Value, int Rank, string? LookIcon = null, string? LookColor = null, string? LookFrame = null);

public sealed record ProgressCounts(int Games, int DifferentGames, int NightGames, int People, int Closest, int SharedDecks, int Likes, int Cards);

/// <summary>What an account has done so far, from the games it finished (those with bots left out everywhere), its daily answers and its shared decks.</summary>
public sealed class ProgressStore(MingleDbContext db)
{
    /// <summary>The days (Armenian time) with a finished game or an answered daily question.</summary>
    public Task<List<DateOnly>> DaysAsync(Guid account, CancellationToken ct = default) =>
        db.Database.SqlQuery<DateOnly>($"""
            SELECT DISTINCT (at AT TIME ZONE 'UTC' + {MingleDay.Armenia})::date AS "Value" FROM game_finishes WHERE account_id = {account} AND NOT bots
            UNION SELECT day FROM daily_answers WHERE account_id = {account}
            """).ToListAsync(ct);

    // Every player of an online game has a row saved at the same moment, so the moment says who played together.
    public Task<ProgressCounts> CountsAsync(Guid account, CancellationToken ct = default) =>
        db.Database.SqlQuery<ProgressCounts>($"""
            SELECT count(*)::int AS games,
                   count(DISTINCT game)::int AS different_games,
                   (count(*) FILTER (WHERE extract(hour FROM at AT TIME ZONE 'UTC' + {MingleDay.Armenia}) < 5))::int AS night_games,
                   (SELECT count(DISTINCT o.account_id)::int FROM game_finishes m JOIN game_finishes o ON o.at = m.at AND o.game = m.game AND o.online
                     WHERE m.account_id = {account} AND m.online AND NOT m.bots AND o.account_id <> {account}) AS people,
                   (SELECT coalesce(max(n), 0)::int FROM (SELECT count(*) AS n FROM game_finishes m JOIN game_finishes o ON o.at = m.at AND o.game = m.game AND o.online
                     WHERE m.account_id = {account} AND m.online AND NOT m.bots AND o.account_id <> {account} GROUP BY o.account_id) with_one) AS closest,
                   (SELECT count(*)::int FROM decks WHERE owner_id = {account} AND shared_at IS NOT NULL AND NOT hidden) AS shared_decks,
                   (SELECT count(*)::int FROM deck_likes l JOIN decks d ON d.id = l.deck_id WHERE d.owner_id = {account}) AS likes,
                   (SELECT count(*)::int FROM card_plays WHERE account_id = {account}) AS cards
            FROM game_finishes WHERE account_id = {account} AND NOT bots
            """).SingleAsync(ct);

    /// <summary>
    /// The top of a board, and <paramref name="me"/> after it when lower: all the XP (games and daily answers), or with
    /// <paramref name="gamesSince"/> the games finished since then. <paramref name="among"/> keeps only those accounts.
    /// </summary>
    public Task<List<LeaderPlace>> LeadersAsync(Guid me, DateTimeOffset? gamesSince, Guid[]? among, int top, CancellationToken ct = default)
    {
        var (games, since, everyone, ids) = (gamesSince is not null, gamesSince ?? DateTimeOffset.UnixEpoch, among is null, among ?? []);
        return db.Database.SqlQuery<LeaderPlace>($"""
            WITH scores AS (
                SELECT account_id, sum(v)::int AS value, sum(t) AS tie, max(at) AS last FROM (
                    SELECT account_id, CASE WHEN {games} THEN 1 ELSE xp END AS v, CASE WHEN {games} THEN xp WHEN bots THEN 0 ELSE 1 END AS t, at
                    FROM game_finishes WHERE NOT {games} OR (at >= {since} AND NOT bots)
                    UNION ALL SELECT account_id, xp, 0, at FROM daily_answers WHERE NOT {games}) x
                WHERE {everyone} OR account_id = ANY({ids})
                GROUP BY account_id HAVING sum(v) > 0),
            -- Equal scores: more XP (or more games) first, then whoever got there first.
            ranked AS (SELECT account_id, value, row_number() OVER (ORDER BY value DESC, tie DESC, last, account_id)::int AS rank FROM scores)
            SELECT r.account_id AS id, coalesce(nullif(a.display_name, ''), a.user_name, '?') AS name, r.value, r.rank, a.look_icon, a.look_color, a.look_frame
            FROM ranked r JOIN accounts a ON a.id = r.account_id
            WHERE r.rank <= {top} OR r.account_id = {me}
            ORDER BY r.rank
            """).ToListAsync(ct);
    }

    /// <summary>Whoever finished an online game with this account, the most recent first.</summary>
    public Task<List<Guid>> PlayedWithAsync(Guid me, CancellationToken ct = default) =>
        (from m in db.GameFinishes
         where m.AccountId == me && m.Online && !m.Bots
         join o in db.GameFinishes on new { m.At, m.Game } equals new { o.At, o.Game }
         where o.Online && o.AccountId != me
         group m.At by o.AccountId into last
         orderby last.Max() descending
         select last.Key).Take(200).ToListAsync(ct);

    /// <summary>How many online games both finished together.</summary>
    public Task<int> TogetherAsync(Guid one, Guid other, CancellationToken ct = default) =>
        db.GameFinishes.CountAsync(a => a.AccountId == one && a.Online && !a.Bots && db.GameFinishes.Any(b => b.AccountId == other && b.Online && b.At == a.At && b.Game == a.Game), ct);
}
