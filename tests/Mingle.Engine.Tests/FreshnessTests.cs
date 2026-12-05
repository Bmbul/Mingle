using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class FreshnessTests
{
    private static readonly Player[] Four = [.. Enumerable.Range(1, 4).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];
    private static readonly DateTimeOffset Day = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static Card Statement(string id) => new(id, CardKinds.NeverHaveI.Id, 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"I have never {id}")));

    private static Card[] Ten => [.. Enumerable.Range(0, 10).Select(i => Statement($"c{i}"))];

    [Fact]
    public void Cards_nobody_played_come_first_then_fewest_players_then_oldest()
    {
        var fresh = new CardFreshness(new Dictionary<string, CardSeen>
        {
            ["c0"] = new(3, Day), ["c1"] = new(1, Day.AddDays(2)), ["c2"] = new(1, Day), ["c3"] = new(2, Day),
        });
        for (var seed = 0; seed < 20; seed++)
        {
            var order = Ten.Freshest(fresh, new Random(seed)).Select(c => c.Id).ToList();
            Assert.Equal(["c2", "c1", "c3", "c0"], order[6..]);
        }
    }

    [Fact]
    public void A_game_deals_unplayed_cards_and_says_which_it_showed()
    {
        var seen = Ten.Take(7).ToDictionary(c => c.Id, _ => new CardSeen(1, Day));
        var game = new NeverGame(Four, Ten, new NeverSettings(3, [1]), seed: 5, fresh: new CardFreshness(seen));
        game.Next();
        Assert.Equal(2, game.PlayedCardIds.Count());
        Assert.All(game.PlayedCardIds, id => Assert.DoesNotContain(id, seen.Keys));
    }

    [Fact]
    public void The_questions_game_deals_unplayed_cards_too()
    {
        var cards = Enumerable.Range(0, 6).Select(i => new Card($"q{i}", CardKinds.NeverHaveI.Id, 1, [],
            ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Question {i}")))).ToImmutableArray();
        var seen = new CardFreshness(cards.Take(5).ToDictionary(c => c.Id, _ => new CardSeen(1, Day)));
        for (var seed = 0; seed < 10; seed++)
        {
            var card = new CardSelector().Pick(new SelectionContext(cards, new HashSet<string>(), 1,
                new GameSettings { CardCount = 3, MinDepth = 1, MaxDepth = 1 }, seed, seen));
            Assert.Equal("q5", card!.Id);
        }
    }
}
