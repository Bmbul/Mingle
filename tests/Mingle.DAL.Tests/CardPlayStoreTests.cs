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
    public async Task An_unlock_belongs_to_one_account_and_stays()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var now = DateTimeOffset.UtcNow;
        var plays = new CardPlayStore(db);
        await plays.RecordAsync([ani], ["a", "b"], now);
        Assert.Equal((2, 0), (await plays.CountAsync(ani), await plays.CountAsync(arman)));

        var store = new UnlockStore(db);
        await store.AddAsync(ani, "game:mafia", now);
        await store.AddAsync(ani, "game:mafia", now); // a second tap changes nothing
        await plays.ClearAsync(ani); // "start over" keeps unlocks
        Assert.Equal(["game:mafia"], await store.GetAsync([ani]));
        Assert.Empty(await store.GetAsync([arman]));
        Assert.Single(await store.GetAsync([ani, arman]));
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
