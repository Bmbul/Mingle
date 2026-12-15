using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API;

/// <summary>Pays the badge levels an account reached and was not paid for yet; null when there were none.</summary>
public interface IBadgePayer
{
    Task<List<BadgeUp>?> PayBadgesAsync(Guid account, int[] amounts, CancellationToken ct = default);
}

/// <summary>An account's day streak and badges, worked out from what it did; nothing of them is stored, so old games count too.</summary>
public sealed class PlayerProgress(ProgressStore store, CoinStore coins, TimeProvider clock) : IBadgePayer
{
    public async Task<StreakInfo> StreakAsync(Guid account, CancellationToken ct = default) =>
        Streak(await store.DaysAsync(account, ct), MingleDay.Of(clock.GetUtcNow()));

    public async Task<Progress> GetAsync(Guid account, CancellationToken ct = default)
    {
        var streak = await StreakAsync(account, ct);
        var counts = await store.CountsAsync(account, ct);
        return new(streak, Badges(counts, streak.Best), counts.Cards);
    }

    /// <summary>Pays the badge levels this account reached and was not paid for yet; null when there were none.</summary>
    public async Task<List<BadgeUp>?> PayBadgesAsync(Guid account, int[] amounts, CancellationToken ct = default)
    {
        var badges = (await GetAsync(account, ct)).Badges;
        var paid = await coins.PayBadgesAsync(account, badges.Select(b => (b.Id, b.Level)), amounts, clock.GetUtcNow(), ct);
        return paid.Count == 0 ? null : [.. paid.GroupBy(p => p.Badge)
            .Select(g => (Badge: badges.First(b => b.Id == g.Key), Coins: g.Sum(p => p.Coins)))
            .Select(x => new BadgeUp(x.Badge.Id, x.Badge.Level, x.Badge.Steps, x.Badge.Reached, x.Coins))];
    }

    /// <summary>Days in a row. A single missed day is forgiven when no other was forgiven in the seven days before it.</summary>
    public static StreakInfo Streak(IEnumerable<DateOnly> days, DateOnly today)
    {
        var (run, best) = (0, 0);
        DateOnly? last = null, forgiven = null;
        foreach (var day in days.Where(d => d <= today).Distinct().Order())
        {
            if (last is { } l && Continues(l, forgiven, day))
            {
                if (day == l.AddDays(2)) forgiven = l.AddDays(1);
                run++;
            }
            else (run, forgiven) = (1, null);
            (last, best) = (day, Math.Max(best, run));
        }
        // Not lost while something today would still continue it.
        var alive = last is { } end && (end == today || Continues(end, forgiven, today));
        return new(alive ? run : 0, best, last == today);
    }

    /// <summary>Where an account is in the seven growing rewards for answering the daily question; a missed day is forgiven like in the streak.</summary>
    /// <param name="answered">The days it answered on.</param>
    public static RewardWeek Week(IEnumerable<DateOnly> answered, DateOnly today, Guid account, XpSettings xp)
    {
        var streak = Streak(answered, today);
        var before = streak.Today ? streak.Current - 1 : streak.Current;
        // The whole week a little more or less, so a later day never gives less than an earlier one.
        // Seeded: the same every time it is asked, so what the screen promised is what is given.
        var percent = xp.Roll(100, new Random(account.GetHashCode() ^ (before / DailyRules.RewardDays)));
        return new(before % DailyRules.RewardDays + 1, [.. Enumerable.Range(1, DailyRules.RewardDays).Select(day => xp.DailyOn(day) * percent / 100)]);
    }

    private static bool Continues(DateOnly last, DateOnly? forgiven, DateOnly day) =>
        day == last.AddDays(1) || (day == last.AddDays(2) && (forgiven is not { } f || last.AddDays(1) >= f.AddDays(7)));

    /// <summary>Every badge in the order it is shown, earned or not.</summary>
    public static List<BadgeInfo> Badges(ProgressCounts c, int bestStreak) =>
    [
        Badge("first", c.Games, 1),
        Badge("streak", bestStreak, 3, 10, 30),
        Badge("veteran", c.Games, 10, 50, 200),
        Badge("explorer", c.DifferentGames, 5, 10, 20),
        Badge("pair", c.Closest, 5, 20, 50),
        Badge("company", c.People, 3, 10, 30),
        Badge("owl", c.NightGames, 1, 10, 30),
        Badge("maker", c.SharedDecks, 1, 3, 10),
        Badge("loved", c.Likes, 5, 25, 100),
    ];

    private static BadgeInfo Badge(string id, int have, params int[] steps)
    {
        var level = steps.Count(s => have >= s);
        return new(id, level, have, steps[Math.Min(level, steps.Length - 1)], level == 0 ? 0 : steps[level - 1], steps.Length);
    }
}
