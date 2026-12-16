using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API;

/// <summary>Gives accounts XP and coins for the games they finish.</summary>
public sealed class XpAwards(IXpStore store, IBadgePayer progress, GameConfigStore config, TimeProvider clock)
{
    private DateTimeOffset Today() => MingleDay.Start(MingleDay.Of(clock.GetUtcNow()));

    public async Task<Dictionary<Guid, int>> TotalsAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default) =>
        (await store.GetAsync(accounts, Today(), ct)).ToDictionary(x => x.Key, x => x.Value.Total);

    /// <summary>The highest level among these accounts; 1 when none has XP.</summary>
    public async Task<int> LevelAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default) =>
        config.Current.Xp.LevelAt((await TotalsAsync(accounts, ct)).Values.DefaultIfEmpty().Max());

    /// <summary>These accounts finished a game: saves what each gets and returns it.</summary>
    /// <param name="bots">The bots one person played with: with any, the game gives only a part, and is not the day's first.</param>
    // shortcut: two one-phone games sent at the same instant can both pass the daily limit, add a lock if XP ever buys something.
    public async Task<Dictionary<Guid, XpGain>> GiveAsync(string game, bool online, IReadOnlyDictionary<Guid, bool> won, IReadOnlyList<BotLevel>? bots = null, CancellationToken ct = default)
    {
        var rules = config.Current.Xp;
        var coins = config.Current.Features.Coins ? config.Current.Coins : null;
        var withBots = bots is { Count: > 0 };
        var percent = config.Current.Bots.Percent(bots ?? []);
        // Rounded up or down by chance, so a small part of a few coins is not always nothing.
        int Part(int full) => (full * percent + Random.Shared.Next(100)) / 100;
        var before = await store.GetAsync([.. won.Keys], Today(), ct);
        var gains = new Dictionary<Guid, XpGain>();
        foreach (var (account, winner) in won)
        {
            var row = before.GetValueOrDefault(account) ?? XpRow.None;
            if (!online && row.PhoneGames >= rules.PhonePerDay) { gains[account] = new(0, row.Total); continue; }
            var forWin = winner ? Part(rules.Roll(rules.Win, Random.Shared)) : 0;
            var first = row.Games == 0 && !withBots ? rules.Roll(rules.FirstToday, Random.Shared) : 0;
            var xp = Part(rules.Roll(rules.Finish, Random.Shared)) + forWin + first;
            gains[account] = new(xp, row.Total + xp, forWin, first, Part(coins?.RollGame(Random.Shared) ?? 0));
        }
        var now = clock.GetUtcNow(); // the same for everyone in the game
        await store.AddAsync(gains.Where(g => g.Value.Xp > 0)
            .Select(g => new GameFinish { AccountId = g.Key, Game = game, Online = online, Bots = withBots, Xp = g.Value.Xp, Coins = g.Value.Coins, At = now }), ct);
        if (coins is not null)
            foreach (var (account, gain) in gains.Where(g => g.Value.Xp > 0).ToList())
                if (await progress.PayBadgesAsync(account, [.. coins.Badge], ct) is { } badges)
                    gains[account] = gain with { Badges = badges };
        return gains;
    }
}
