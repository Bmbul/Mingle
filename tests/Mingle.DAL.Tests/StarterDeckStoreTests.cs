using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;
using Mingle.Engine;
using GameCard = Mingle.Engine.Card;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class StarterDeckStoreTests(PostgresFixture postgres)
{
    private static GameCard Open(string id, string en, string hy, params string[] topics) =>
        new(id, "open", 2, [.. topics], ImmutableDictionary<Lang, CardText>.Empty
            .Add(Lang.En, new CardText(en)).Add(Lang.Hy, new CardText(hy)));

    private static GameCard Choice(string id, string a, string b) =>
        new(id, "wyr", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("Would you rather…", [a, b])));

    private static GameDeck Deck(string name, params GameCard[] cards) =>
        new("", ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, name).Add(Lang.Hy, name + " hy"), [.. cards]);

    [Fact]
    public async Task A_published_deck_is_a_starter_deck_with_curated_cards()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new StarterDeckStore(db);
        var before = (await new DbDeckSource(db).GetDecksAsync([])).Length;

        var id = await store.PublishAsync(null, Deck("Admin deck", Open("new-0", "Best trip?", "Լավագույն ճամփորդությո՞ւնը։", "travel"), Choice("new-1", "Tea", "Coffee")));
        db.ChangeTracker.Clear();

        var decks = await new DbDeckSource(db).GetDecksAsync([]);
        Assert.Equal(before + 1, decks.Length);
        var deck = decks.Single(d => d.Id == id.ToString());
        Assert.Equal("Admin deck", deck.NameFor(Lang.En));
        Assert.Equal(["travel"], deck.Cards[0].Topics.ToArray());
        Assert.Equal(2, deck.Cards[0].Depth);
        Assert.Equal(["Tea", "Coffee"], deck.Cards[1].Texts[Lang.En].Options.ToArray());
        Assert.All(deck.Cards, c => Assert.True(Guid.TryParse(c.Id, out _)));
        var cardIds = deck.Cards.Select(x => Guid.Parse(x.Id)).ToList();
        Assert.All(await db.Cards.Where(c => cardIds.Contains(c.Id)).ToListAsync(),
            c => Assert.Equal(CardSource.Curated, c.Source));
    }

    [Fact]
    public async Task Republishing_an_exported_deck_updates_its_cards_in_place_everywhere()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new StarterDeckStore(db);
        var id = await store.PublishAsync(null, Deck("Mine", Open("new-0", "Old?", "Հի՞ն։", "love"), Choice("new-1", "A", "B")));
        db.ChangeTracker.Clear();
        var exported = (await store.GetAllAsync()).Single(d => d.Id == id.ToString());
        // A player's deck holds the first card too.
        var (userDeckId, _) = await new UserDeckStore(db).CreateAsync(exported with { Cards = [exported.Cards[0]] });
        db.ChangeTracker.Clear();

        var changed = exported with
        {
            Names = exported.Names.SetItem(Lang.En, "Mine, better"),
            Cards =
            [
                exported.Cards[0] with { Texts = exported.Cards[0].Texts.SetItem(Lang.En, new CardText("New?")), Topics = ["childhood"] },
                Open("new-2", "Added?", "Ավելացա՞վ։"),
            ],
        };
        Assert.Equal(id, await store.PublishAsync(id, changed));
        db.ChangeTracker.Clear();

        var deck = (await store.GetAllAsync()).Single(d => d.Id == id.ToString());
        Assert.Equal("Mine, better", deck.NameFor(Lang.En));
        Assert.Equal(["New?", "Added?"], deck.Cards.Select(c => c.Texts[Lang.En].Text).ToArray());
        Assert.Equal(exported.Cards[0].Id, deck.Cards[0].Id);
        Assert.Equal(["childhood"], deck.Cards[0].Topics.ToArray());
        // The card left the deck but still exists; the player's deck sees the new text.
        Assert.True(await db.Cards.AnyAsync(c => c.Id == Guid.Parse(exported.Cards[1].Id)));
        var userDeck = (await new UserDeckStore(db).GetAsync(userDeckId))!;
        Assert.Equal("New?", userDeck.Cards[0].Texts[Lang.En].Text);
    }

    [Fact]
    public async Task A_removed_deck_leaves_the_game_but_its_cards_stay()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new StarterDeckStore(db);
        var id = await store.PublishAsync(null, Deck("Short-lived", Open("new-0", "Bye?", "Ցտեսությո՞ւն։")));
        db.ChangeTracker.Clear();
        var cardId = Guid.Parse((await store.GetAllAsync()).Single(d => d.Id == id.ToString()).Cards[0].Id);

        Assert.True(await store.DeleteAsync(id));
        Assert.False(await store.DeleteAsync(id));
        db.ChangeTracker.Clear();

        Assert.DoesNotContain(await store.GetAllAsync(), d => d.Id == id.ToString());
        Assert.True(await db.Cards.AnyAsync(c => c.Id == cardId));
    }

    [Fact]
    public async Task Player_decks_cannot_be_changed_or_removed_as_starter_decks()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (userDeckId, _) = await new UserDeckStore(db).CreateAsync(Deck("Player's", Open("x", "Mine?", "Իմը՞։")));
        db.ChangeTracker.Clear();
        var store = new StarterDeckStore(db);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => store.PublishAsync(userDeckId, Deck("Taken", Open("new-0", "Hi?", "Բարև՞։"))));
        Assert.False(await store.DeleteAsync(userDeckId));
        await Assert.ThrowsAsync<FormatException>(() => store.PublishAsync(null, Deck("Bad topic", Open("new-0", "Hi?", "Բարև՞։", "no-such-topic"))));
    }

    [Fact]
    public async Task A_removed_card_leaves_every_game_but_the_admin_still_sees_it()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new StarterDeckStore(db);
        var id = await store.PublishAsync(null, Deck("Tagged", Open("new-0", "Keep?", "Մնա՞։"), Open("new-1", "Weak?", "Թո՞ւյլ։")));
        db.ChangeTracker.Clear();
        var cards = (await store.GetAllAsync()).Single(d => d.Id == id.ToString()).Cards;
        var (userDeckId, _) = await new UserDeckStore(db).CreateAsync(Deck("Player's", cards[1]));
        db.ChangeTracker.Clear();

        Assert.True(await store.SetTagAsync(Guid.Parse(cards[0].Id), new CardTag(CardReview.Good, null)));
        Assert.True(await store.SetTagAsync(Guid.Parse(cards[1].Id), new CardTag(CardReview.Remove, "  boring  ")));
        Assert.False(await store.SetTagAsync(Guid.NewGuid(), new CardTag(CardReview.Good, null)));
        db.ChangeTracker.Clear();

        var played = (await new DbDeckSource(db).GetDecksAsync([])).Single(d => d.Id == id.ToString());
        Assert.Equal(["Keep?"], played.Cards.Select(c => c.Texts[Lang.En].Text).ToArray());
        Assert.Empty((await new UserDeckStore(db).GetAsync(userDeckId))!.Cards);
        Assert.Equal(2, (await store.GetAllAsync()).Single(d => d.Id == id.ToString()).Cards.Length);
        var tags = await store.GetTagsAsync(cards.Select(c => Guid.Parse(c.Id)));
        Assert.Equal(new CardTag(CardReview.Remove, "boring"), tags[Guid.Parse(cards[1].Id)]);

        // Untagging brings the card back.
        Assert.True(await store.SetTagAsync(Guid.Parse(cards[1].Id), new CardTag(null, null)));
        db.ChangeTracker.Clear();
        Assert.Equal(2, (await new DbDeckSource(db).GetDecksAsync([])).Single(d => d.Id == id.ToString()).Cards.Length);
        Assert.Null((await db.Cards.SingleAsync(c => c.Id == Guid.Parse(cards[1].Id))).ReviewedAt);
    }

    [Fact]
    public async Task Publishing_sets_the_tags_it_is_given_and_keeps_the_others()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new StarterDeckStore(db);
        var id = await store.PublishAsync(null, Deck("Tags", Open("new-0", "A?", "Ա՞։"), Open("new-1", "B?", "Բ՞։")),
            new Dictionary<string, CardTag> { ["new-0"] = new(CardReview.Language, "ru is off") });
        db.ChangeTracker.Clear();
        var cards = (await store.GetAllAsync()).Single(d => d.Id == id.ToString()).Cards;
        var tags = await store.GetTagsAsync(cards.Select(c => Guid.Parse(c.Id)));
        Assert.Equal(new CardTag(CardReview.Language, "ru is off"), tags[Guid.Parse(cards[0].Id)]);
        Assert.False(tags.ContainsKey(Guid.Parse(cards[1].Id)));

        // Republishing without tags (an old file) keeps the tag.
        await store.PublishAsync(id, Deck("Tags", cards[0], cards[1]));
        db.ChangeTracker.Clear();
        Assert.Equal(CardReview.Language, (await store.GetTagsAsync([Guid.Parse(cards[0].Id)]))[Guid.Parse(cards[0].Id)].Review);
    }
}
