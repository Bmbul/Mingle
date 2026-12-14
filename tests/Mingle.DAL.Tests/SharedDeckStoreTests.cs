using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;
using Mingle.Engine;
using GameCard = Mingle.Engine.Card;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class SharedDeckStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    private static async Task<Guid> AccountAsync(MingleDbContext db, string name)
    {
        var account = new Account { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@example.com", DisplayName = name + "!" };
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    private static async Task<Guid> DeckAsync(MingleDbContext db, Guid owner, string kind = "open", int cards = 5, Lang lang = Lang.Hy) =>
        (await new UserDeckStore(db).CreateAsync(new GameDeck("", ImmutableDictionary<Lang, string>.Empty.Add(lang, "Deck"),
            [.. Enumerable.Range(1, cards).Select(i => new GameCard("", kind, 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(lang, new CardText($"Card {i}"))))]), owner)).Id;

    [Fact]
    public async Task Only_shared_decks_are_listed_by_game_and_language_and_stay_private_until_then()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new SharedDeckStore(db);
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var (questions, never, russian, small) = (await DeckAsync(db, ani), await DeckAsync(db, ani, "never"), await DeckAsync(db, ani, lang: Lang.Ru), await DeckAsync(db, ani, cards: 4));
        Assert.Empty((await store.ListAsync(null, Lang.Hy, null, 0)).Decks);

        Assert.Equal(ShareResult.NotFound, await store.ShareAsync(questions, arman, true, Now)); // not his deck
        Assert.Equal(ShareResult.TooFewCards, await store.ShareAsync(small, ani, true, Now));
        foreach (var (id, i) in new[] { questions, never, russian }.Select((d, i) => (d, i)))
            Assert.Equal(ShareResult.Done, await store.ShareAsync(id, ani, true, Now.AddMinutes(i)));

        var all = (await store.ListAsync(arman, Lang.Hy, null, 0)).Decks;
        Assert.Equal([never, questions], all.Select(d => d.Id)); // newest first, no Russian-only deck
        Assert.All(all, d => Assert.Equal(("Ani!", 5, false), (d.Owner, d.Cards, d.Mine)));
        Assert.Equal(never, Assert.Single((await store.ListAsync(arman, Lang.Hy, DeckStyle.Never, 0)).Decks).Id);
        Assert.Empty((await store.ListAsync(ani, Lang.Hy, null, 0)).Decks); // her own are not among the others'
        Assert.Equal(2, (await store.ListAsync(ani, Lang.Hy, null, 0, owner: ani)).Decks.Count(d => d.Mine));
        Assert.Equal(russian, Assert.Single((await store.ListAsync(null, Lang.Ru, null, 0)).Decks).Id);

        await store.ShareAsync(never, ani, false, Now);
        Assert.Equal(questions, Assert.Single((await store.ListAsync(null, Lang.Hy, null, 0)).Decks).Id);
    }

    [Fact]
    public async Task The_list_comes_in_pages()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new SharedDeckStore(db);
        var ani = await AccountAsync(db, "Ani");
        for (var i = 0; i < SharedDeckStore.PageSize + 1; i++) await store.ShareAsync(await DeckAsync(db, ani), ani, true, Now);

        var (first, more) = await store.ListAsync(null, Lang.Hy, null, 0);
        var (second, noMore) = await store.ListAsync(null, Lang.Hy, null, first.Count);
        Assert.True(more);
        Assert.False(noMore);
        Assert.Equal(SharedDeckStore.PageSize + 1, first.Concat(second).Select(d => d.Id).Distinct().Count());
    }

    [Fact]
    public async Task Getting_a_deck_counts_each_player_once_and_outlives_the_sharing()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new SharedDeckStore(db);
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var deck = await DeckAsync(db, ani);
        Assert.False(await store.GetAsync(deck, arman, Now)); // not shared yet
        await store.ShareAsync(deck, ani, true, Now);
        Assert.False(await store.GetAsync(deck, ani, Now)); // her own

        Assert.True(await store.GetAsync(deck, arman, Now));
        Assert.True(await store.GetAsync(deck, arman, Now));
        Assert.Equal([(deck, "Ani!")], await store.GotAsync(arman));
        Assert.Equal((1, true), ((await store.StateAsync(deck, arman))!.Gets, (await store.StateAsync(deck, arman))!.Got));

        await store.DropAsync(deck, arman);
        Assert.Empty(await store.GotAsync(arman));
        Assert.Equal(1, (await store.StateAsync(deck, null))!.Gets); // still counted
        await store.GetAsync(deck, arman, Now);
        Assert.Equal(1, (await store.StateAsync(deck, null))!.Gets); // and not twice

        await store.ShareAsync(deck, ani, false, Now);
        Assert.Equal([(deck, "Ani!")], await store.GotAsync(arman));

        await new UserDeckStore(db).DeleteAsync(deck, null, ani);
        Assert.Empty(await db.DeckGets.ToListAsync());
    }

    [Fact]
    public async Task A_deck_opens_for_others_only_while_it_is_shared()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (store, decks) = (new SharedDeckStore(db), new UserDeckStore(db));
        var (ani, arman, lia) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Lia"));
        var deck = await DeckAsync(db, ani);
        async Task<bool> Opens(params Guid[] accounts) => (await decks.OpenAsync([deck], accounts)).Length == 1;

        Assert.True(await Opens(ani));
        Assert.True(await Opens(arman, ani)); // a room she sits in
        Assert.False(await Opens(arman));
        Assert.False(await Opens()); // a guest with the link

        await store.ShareAsync(deck, ani, true, Now);
        Assert.True(await Opens());
        await store.GetAsync(deck, arman, Now);

        await store.ShareAsync(deck, ani, false, Now);
        Assert.False(await Opens());
        Assert.False(await Opens(lia));
        Assert.True(await Opens(arman)); // he got it while it was shared

        await store.ShareAsync(deck, ani, true, Now);
        await store.SetHiddenAsync(deck, true);
        Assert.False(await Opens(lia));
        Assert.True(await Opens(ani));

        // Made on a phone before there were accounts: the key opens it.
        var (old, key) = await decks.CreateAsync((await decks.GetAsync(deck))!);
        Assert.Empty(await decks.OpenAsync([old], []));
        Assert.Empty(await decks.OpenAsync([old], [], "wrong"));
        Assert.Single(await decks.OpenAsync([old], [], key));
    }

    [Fact]
    public async Task Each_account_likes_a_deck_once_and_the_most_liked_can_come_first()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new SharedDeckStore(db);
        var (ani, arman, lia) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Lia"));
        var (old, middle, fresh) = (await DeckAsync(db, ani), await DeckAsync(db, ani), await DeckAsync(db, ani));
        Assert.False(await store.LikeAsync(old, arman, Now)); // not shared yet
        foreach (var (id, i) in new[] { old, middle, fresh }.Select((d, i) => (d, i))) await store.ShareAsync(id, ani, true, Now.AddMinutes(i));
        Assert.False(await store.LikeAsync(old, ani, Now)); // her own

        Assert.True(await store.LikeAsync(old, arman, Now));
        Assert.True(await store.LikeAsync(old, arman, Now));
        Assert.True(await store.LikeAsync(old, lia, Now));
        Assert.True(await store.LikeAsync(middle, lia, Now));
        Assert.Equal([(old, 2), (middle, 1), (fresh, 0)], (await store.ListAsync(null, Lang.Hy, null, 0, best: true)).Decks.Select(d => (d.Id, d.Likes)));
        Assert.Equal([fresh, middle, old], (await store.ListAsync(null, Lang.Hy, null, 0)).Decks.Select(d => d.Id));
        Assert.Equal((2, true), await LikesAsync(arman));
        Assert.Equal((2, false), await LikesAsync(null));

        await store.UnlikeAsync(old, arman);
        Assert.Equal((1, false), await LikesAsync(arman));
        await new UserDeckStore(db).DeleteAsync(old, null, ani);
        Assert.Equal(middle, Assert.Single(await db.DeckLikes.ToListAsync()).DeckId);

        async Task<(int, bool)> LikesAsync(Guid? me) => (await store.StateAsync(old, me)) is { } s ? (s.Likes, s.Liked) : default;
    }

    [Fact]
    public async Task A_reported_deck_reaches_the_admin_who_can_hide_it_for_good()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new SharedDeckStore(db);
        var (ani, arman) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"));
        var (bad, fine) = (await DeckAsync(db, ani), await DeckAsync(db, ani));
        await store.ShareAsync(bad, ani, true, Now);
        await store.ShareAsync(fine, ani, true, Now.AddMinutes(1));

        Assert.False(await store.ReportAsync(bad, ani, Now));
        Assert.True(await store.ReportAsync(bad, arman, Now));
        Assert.True(await store.ReportAsync(bad, arman, Now));
        var list = await store.AdminListAsync();
        Assert.Equal([(bad, 1), (fine, 0)], list.Select(d => (d.Id, d.Reports)));

        Assert.True(await store.SetHiddenAsync(bad, true));
        await store.ShareAsync(bad, ani, false, Now);
        await store.ShareAsync(bad, ani, true, Now); // sharing again does not bring it back
        Assert.Equal(fine, Assert.Single((await store.ListAsync(null, Lang.Hy, null, 0)).Decks).Id);
        Assert.False(await store.GetAsync(bad, arman, Now));
        Assert.Equal((true, 0), (await store.AdminListAsync()).Where(d => d.Id == bad).Select(d => (d.Hidden, d.Reports)).Single());

        await store.SetHiddenAsync(bad, false);
        Assert.Equal(2, (await store.ListAsync(null, Lang.Hy, null, 0)).Decks.Count);
    }
}
