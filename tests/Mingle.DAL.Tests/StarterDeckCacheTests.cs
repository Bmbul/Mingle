using System.Buffers;
using System.Collections.Immutable;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Mingle.DAL.Entities;
using Mingle.Engine;
using Card = Mingle.Engine.Card;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class StarterDeckCacheTests(PostgresFixture postgres)
{
    private static HybridCache NewCache() => new ServiceCollection().AddHybridCache()
        .AddSerializer<StarterDeckSet, StarterDeckSetSerializer>().Services.BuildServiceProvider().GetRequiredService<HybridCache>();

    private static GameDeck Deck(string name) => new("", ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, name),
        [new Card("new-0", "open", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("Why?")))]);

    [Fact]
    public async Task Changes_by_the_admin_are_seen_at_once_through_the_cache()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var cache = NewCache();
        var source = new DbDeckSource(db, cache);
        var before = await source.GetDecksAsync([]);

        var id = await new StarterDeckStore(db, cache).PublishAsync(null, Deck("New one"));
        Assert.Equal(before.Length + 1, (await source.GetDecksAsync([])).Length);

        var pair = before.Take(2).Select(d => Guid.Parse(d.Id)).ToArray();
        Assert.Null(await new PrizeStore(db, cache).AddAsync(new() { StartsOn = new DateOnly(2030, 1, 7), FirstDeckId = pair[0], SecondDeckId = pair[1] }));
        var now = await source.GetDecksAsync([]);
        Assert.DoesNotContain(now, d => pair.Contains(Guid.Parse(d.Id))); // a prize nobody won yet is hidden
        Assert.Contains(now, d => d.Id == id.ToString());

        Assert.True(await new StarterDeckStore(db, cache).DeleteAsync(id));
        Assert.DoesNotContain(await source.GetDecksAsync([]), d => d.Id == id.ToString());
    }

    [Fact]
    public async Task Prize_pairs_and_shop_items_changed_by_the_admin_are_seen_at_once()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var cache = NewCache();
        var (prizes, shop) = (new PrizeStore(db, cache), new CoinStore(db, cache));
        var (pairs, items) = ((await prizes.PairsAsync()).Count, await shop.ItemsAsync(hidden: true));
        var decks = (await new DbDeckSource(db, cache).GetDecksAsync([])).Take(2).Select(d => Guid.Parse(d.Id)).ToArray();

        var pair = new PrizePair { StartsOn = new DateOnly(2030, 1, 7), FirstDeckId = decks[0], SecondDeckId = decks[1] };
        Assert.Null(await prizes.AddAsync(pair));
        Assert.Contains(await prizes.PairsAsync(), p => p.Id == pair.Id && p.StartsOn == pair.StartsOn);
        Assert.True(await prizes.DeleteAsync(pair.Id, new DateOnly(2029, 1, 1)));
        Assert.Equal(pairs, (await prizes.PairsAsync()).Count);

        var item = new ShopItem { Kind = "icon", Value = "🦊", Price = 5 };
        await shop.AddAsync(item);
        Assert.Contains(await shop.ItemsAsync(), i => i.Id == item.Id && i.Price == 5);
        item.Hidden = true;
        Assert.True(await shop.SaveAsync(item));
        Assert.DoesNotContain(await shop.ItemsAsync(), i => i.Id == item.Id);
        Assert.True(await shop.DeleteAsync(item.Id));
        Assert.Equal(items.Select(i => i.Id), (await shop.ItemsAsync(hidden: true)).Select(i => i.Id));
    }

    [Fact]
    public void The_set_comes_back_the_same_from_bytes()
    {
        var deck = Deck("Bytes") with { Id = "6706f8b5-566f-5f8a-8476-c9991fc92f6d" };
        var set = new StarterDeckSet([deck], ["6706f8b5-566f-5f8a-8476-c9991fc92f6d"]);
        var buffer = new ArrayBufferWriter<byte>();
        var serializer = new StarterDeckSetSerializer();

        serializer.Serialize(set, buffer);
        var back = serializer.Deserialize(new ReadOnlySequence<byte>(buffer.WrittenMemory));

        Assert.Equal(DeckJson.WriteMany(set.Decks), DeckJson.WriteMany(back.Decks));
        Assert.Equal(set.Prizes, back.Prizes);
    }
}
