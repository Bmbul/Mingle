using Mingle.DAL.Entities;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class CardPlayStoreTests(PostgresFixture postgres)
{
    private static async Task<Guid> AccountAsync(MingleDbContext db, string name)
    {
        var account = new Account { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@example.com" };
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    [Fact]
    public async Task Xp_is_the_sum_of_an_accounts_finished_games()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var now = DateTimeOffset.UtcNow;
        var store = new XpStore(db);
        await store.AddAsync([
            new() { AccountId = ani, Game = "spy", Online = true, Xp = 47, At = now.AddDays(-2) },
            new() { AccountId = ani, Game = "mafia", Online = true, Xp = 61, At = now },
            new() { AccountId = ani, Game = "alias", Xp = 52, At = now }]);
        var rows = await store.GetAsync([ani, arman], now.AddHours(-1));
        Assert.Equal(new XpRow(160, 2, 1), Assert.Single(rows).Value);
    }

    [Fact]
    public async Task An_online_game_counts_once_for_all_its_players_and_each_phone_game_by_itself()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var now = new DateTimeOffset(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);
        var store = new XpStore(db);
        await store.AddAsync([
            new() { AccountId = ani, Game = "spy", Online = true, Xp = 47, At = now },
            new() { AccountId = arman, Game = "spy", Online = true, Xp = 50, At = now },
            new() { AccountId = ani, Game = "spy", Xp = 50, At = now },
            new() { AccountId = arman, Game = "spy", Xp = 50, At = now },
            new() { AccountId = ani, Game = "spy", Online = true, Xp = 50, At = now.AddDays(-10) },
            new() { AccountId = ani, Game = "mafia", Online = true, Xp = 50, At = now.AddDays(-10) }]);

        Assert.Equal([new("spy", 1, 2, 2, now)], await store.CountsAsync(now.AddDays(-7)));
        Assert.Equal([new("mafia", 1, 0, 1, now.AddDays(-10)), new("spy", 2, 2, 2, now)],
            (await store.CountsAsync(DateTimeOffset.UnixEpoch)).OrderBy(g => g.Game));
    }

    [Fact]
    public async Task Played_cards_count_the_players_who_saw_them_and_start_over_forgets_them()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CardPlayStore(db);
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var now = DateTimeOffset.UtcNow;

        await store.RecordAsync([ani, arman], ["a", "b"], now);
        await store.RecordAsync([ani], ["b", "c"], now.AddHours(1));

        var seen = (await store.SeenAsync([ani, arman])).ToDictionary(s => s.CardId);
        Assert.Equal(2, seen["a"].By);
        Assert.Equal(2, seen["b"].By);
        Assert.Equal(1, seen["c"].By);
        Assert.Equal(now.AddHours(1).ToUnixTimeSeconds(), seen["b"].Last.ToUnixTimeSeconds());
        Assert.Equal(2, db.CardPlays.Single(p => p.AccountId == ani && p.CardId == "b").Times);

        await store.ClearAsync(ani);
        Assert.Equal(["a", "b"], (await store.SeenAsync([ani, arman])).Select(s => s.CardId).Order());
        Assert.Empty(await store.SeenAsync([ani]));
    }
}
