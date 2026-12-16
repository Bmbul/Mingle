using Microsoft.EntityFrameworkCore;
using Mingle.Contracts;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class CoinStoreTests(PostgresFixture postgres)
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);

    private static async Task<Guid> AccountAsync(MingleDbContext db, string name)
    {
        var account = new Account { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@example.com" };
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    private static GameFinish Game(Guid who, int day, int xp = 50, int coins = 10) =>
        new() { AccountId = who, Game = "questions", Xp = xp, Coins = coins, At = MingleDay.Start(Monday.AddDays(day)).AddHours(12) };

    [Fact]
    public async Task Coins_are_what_was_earned_minus_what_was_bought_and_never_go_below_zero()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var ani = await AccountAsync(db, "ani");
        Assert.Equal(0, await store.BalanceAsync(ani));

        db.GameFinishes.AddRange(Game(ani, 0), Game(ani, 1));
        await db.SaveChangesAsync();
        await new DailyStore(db).QuestionAsync(Monday, choose: true);
        await new DailyStore(db).AnswerAsync(Monday, ani, 0, 20, 25, Now);
        Assert.Equal(45, await store.BalanceAsync(ani));

        var item = new ShopItem { Kind = "icon", Value = "🦊", Price = 40 };
        await store.AddAsync(item);
        Assert.False(await store.BuyAsync(ani, Guid.NewGuid(), 46, Now)); // too dear
        Assert.True(await store.BuyAsync(ani, item.Id, item.Price, Now));
        Assert.False(await store.BuyAsync(ani, item.Id, item.Price, Now)); // bought once
        Assert.Equal(5, await store.BalanceAsync(ani));
        Assert.Contains(item.Id, await store.OwnedAsync(ani));

        // Two purchases at once cannot both spend the same coins.
        await using var other = PostgresFixture.Open(db);
        var both = await Task.WhenAll(store.BuyAsync(ani, Guid.NewGuid(), 5, Now), new CoinStore(other).BuyAsync(ani, Guid.NewGuid(), 5, Now));
        Assert.Single(both, ok => ok);
        Assert.Equal(0, await store.BalanceAsync(ani));
        Assert.False(await store.DeleteAsync(item.Id)); // someone bought it
    }

    [Fact]
    public async Task Items_coming_soon_are_not_for_sale_until_the_admin_says_so()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var all = await store.ItemsAsync(hidden: true);
        Assert.All(all, i => Assert.True(ShopRules.Valid(i.Kind, i.Value), i.Value));
        var soon = all.Where(i => i.Soon).ToList();
        Assert.Equal(29, soon.Count);
        Assert.DoesNotContain(await store.ItemsAsync(), i => i.Soon);

        var panda = soon.Single(i => i.Value == "panda");
        (panda.Hidden, panda.Soon) = (false, false);
        Assert.True(await store.SaveAsync(panda));
        Assert.False(Assert.Single(await store.ItemsAsync(), i => i.Value == "panda").Soon);
    }

    [Fact]
    public async Task Each_badge_level_pays_once_even_when_its_count_drops_later()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var ani = await AccountAsync(db, "ani");
        int[] coins = [50, 100, 200];

        Assert.Equal(200, (await store.PayBadgesAsync(ani, [("first", 1), ("streak", 2), ("loved", 0)], coins, Now)).Sum(b => b.Coins)); // 50 + 50 + 100
        Assert.Equal(0, (await store.PayBadgesAsync(ani, [("first", 1), ("streak", 2)], coins, Now)).Sum(b => b.Coins));
        Assert.Equal(200, (await store.PayBadgesAsync(ani, [("streak", 3), ("loved", 0)], coins, Now)).Sum(b => b.Coins)); // only the new level
        Assert.Equal(0, (await store.PayBadgesAsync(ani, [("streak", 1)], coins, Now)).Sum(b => b.Coins)); // went down: nothing is taken back
        Assert.Equal(400, await store.BalanceAsync(ani));
    }

    [Fact]
    public async Task A_finished_week_pays_its_first_places_once_ranked_like_the_board()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var (ani, arman, lilit) = (await AccountAsync(db, "ani"), await AccountAsync(db, "arman"), await AccountAsync(db, "lilit"));
        // Ani and Arman both played twice; Arman got more XP, so he is first. Lilit's game is the next week.
        db.GameFinishes.AddRange(Game(ani, 0), Game(ani, 6), Game(arman, 2, xp: 80), Game(arman, 3), Game(lilit, 7));
        await db.SaveChangesAsync();

        await store.PayWeekAsync(Monday, [300, 200, 100]);
        Assert.Equal((1, 300), await PlaceAsync(arman));
        Assert.Equal((2, 200), await PlaceAsync(ani));
        Assert.Null(await store.WeekAsync(lilit, Monday));

        db.GameFinishes.Add(Game(lilit, 1)); // too late: the week was paid
        await db.SaveChangesAsync();
        await store.PayWeekAsync(Monday, [300, 200, 100]);
        Assert.Null(await store.WeekAsync(lilit, Monday));
        Assert.Equal(300 + 20, await store.BalanceAsync(arman));

        async Task<(int, int)?> PlaceAsync(Guid who) => await store.WeekAsync(who, Monday) is { } w ? (w.Place, w.Coins) : null;
    }

    [Fact]
    public async Task Games_with_bots_give_their_xp_and_coins_but_count_nowhere_else()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var (ani, arman) = (await AccountAsync(db, "ani"), await AccountAsync(db, "arman"));
        var bots = Game(ani, 0);
        bots.Bots = true;
        // Arman was in that room too, and played one without bots later.
        var same = Game(arman, 0);
        same.Bots = same.Online = bots.Online = true;
        db.GameFinishes.AddRange(bots, same, Game(arman, 1));
        await db.SaveChangesAsync();

        Assert.True((await new XpStore(db).GetAsync([ani], MingleDay.Start(Monday)))[ani] is { Total: > 0, Games: 0 });
        Assert.True(await store.BalanceAsync(ani) > 0);
        var progress = new ProgressStore(db);
        Assert.True(await progress.CountsAsync(ani) is { Games: 0, DifferentGames: 0, People: 0, Closest: 0 });
        Assert.Empty(await progress.DaysAsync(ani));
        Assert.Empty(await progress.PlayedWithAsync(ani));
        Assert.Equal(0, await progress.TogetherAsync(ani, arman));
        Assert.Equal(1, Assert.Single(await new XpStore(db).CountsAsync(DateTimeOffset.UnixEpoch)).Players);
        Assert.Equal([arman], (await progress.LeadersAsync(ani, MingleDay.Start(Monday), null, 10)).Select(p => p.Id));
        Assert.Equal(2, (await progress.LeadersAsync(ani, null, null, 10)).Count);
        Assert.Empty(await new PrizeStore(db).GameDaysAsync(ani, Monday));
        await store.PayWeekAsync(Monday, [300, 200]);
        Assert.Null(await store.WeekAsync(ani, Monday));
    }

    [Fact]
    public async Task Looks_are_put_on_and_taken_off_and_plain_accounts_are_left_out()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new CoinStore(db);
        var (ani, arman) = (await AccountAsync(db, "ani"), await AccountAsync(db, "arman"));
        await store.WearAsync(ani, "icon", "🦊");
        await store.WearAsync(ani, "frame", "gold");
        Assert.Equal(new LookRow(ani, "🦊", null, "gold", null), Assert.Single(await store.LooksAsync([ani, arman])).Value);

        await store.WearAsync(ani, "icon", null);
        await store.WearAsync(ani, "frame", null);
        Assert.Empty(await store.LooksAsync([ani, arman]));
    }
}
