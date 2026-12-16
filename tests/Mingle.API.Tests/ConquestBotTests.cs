using System.Collections.Immutable;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class ConquestBotTests
{
    public static TheoryData<string> Maps => [.. ConquestBoard.Maps.Select(m => m.Id)];

    /// <summary>Plays to the end; an order the rules refuse throws.</summary>
    private static ConquestGame Play(string map, int players, int seed, Func<string, ConquestView, ConquestSettings, Random, ConquestOrders> orders)
    {
        var random = new Random(seed);
        var settings = new ConquestSettings(Map: map);
        var seats = Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"p{i}", Lang.Hy)).ToList();
        var game = new ConquestGame(seats, settings, seed, default);
        while (game.Stage != ConquestStage.Ended)
        {
            foreach (var p in seats.Where(p => !game.IsOut(p.Id)))
                game.Send(p.Id, orders(p.Id, game.ForPlayer(p.Id, default), settings, random), default);
            game.Next(default);
        }
        return game;
    }

    [Theory, MemberData(nameof(Maps))]
    public void Its_orders_always_follow_the_rules(string map)
    {
        foreach (var (players, level) in new[] { (2, BotLevel.Hard), (6, BotLevel.Hard), (6, BotLevel.Easy) })
            Play(map, players, 7, (me, view, settings, random) => ConquestBot.Orders(view, settings, me, random, level));
    }

    [Theory, MemberData(nameof(Maps))]
    public void It_beats_a_player_who_only_piles_up_armies(string map)
    {
        for (var seed = 0; seed < 5; seed++)
            Assert.Equal("p0", Assert.Single(Play(map, 2, seed, (me, view, settings, random) =>
                me == "p0" ? ConquestBot.Orders(view, settings, me, random, BotLevel.Hard)
                : new(ImmutableDictionary<int, int>.Empty.Add(view.Lands.Select((l, i) => (l, i)).Where(x => x.l.Owner == me).MaxBy(x => x.l.Armies).i, view.Armies), null, [])).Winners));
    }
}
