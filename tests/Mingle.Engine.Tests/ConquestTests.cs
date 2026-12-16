using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class ConquestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 21, 0, 0, TimeSpan.Zero);
    private static readonly ConquestSettings Rules = new();

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    /// <summary>Every castle nobody's with one army, except the ones given.</summary>
    private static ConquestGame Board(int players, params (int Land, string? Owner, int Armies, bool General)[] set)
    {
        var lands = Enumerable.Repeat(new ConquestLand(null, 1, false), ConquestBoard.Lands.Length).ToArray();
        foreach (var (land, owner, armies, general) in set) lands[land] = new(owner, armies, general);
        return new ConquestGame(People(players), Rules, 1, Now, lands);
    }

    private static ConquestOrders Orders(ConquestGame g, string me, int placeOn, params ConquestMove[] moves) =>
        new(ImmutableDictionary<int, int>.Empty.Add(placeOn, g.ArmiesFor(me)), null, [.. moves]);

    [Fact]
    public void Roads_go_both_ways_and_every_castle_is_reachable()
    {
        Assert.False(ConquestBoard.Joined(5, 14)); // a river
        Assert.False(ConquestBoard.Joined(4, 7)); // a mountain ridge
        foreach (var l in ConquestBoard.Lands)
            Assert.All(l.Roads, r => Assert.Contains(l.Id, ConquestBoard.Lands[r].Roads));
        var seen = new HashSet<int> { 0 };
        var todo = new Queue<int>([0]);
        while (todo.TryDequeue(out var at))
            foreach (var r in ConquestBoard.Lands[at].Roads) if (seen.Add(r)) todo.Enqueue(r);
        Assert.Equal(ConquestBoard.Lands.Length, seen.Count);
        Assert.Equal(6, ConquestBoard.RegionBonus.Length);
    }

    [Theory]
    [InlineData("armenia", 15), InlineData("tigran", 23), InlineData("greece", 23)]
    public void Every_history_map_holds_together(string id, int castles)
    {
        var map = ConquestBoard.Get(id);
        Assert.Equal(id, map.Id);
        Assert.Equal(castles, map.Lands.Length);
        foreach (var l in map.Lands)
            Assert.All(l.Roads, r => Assert.Contains(l.Id, map.Lands[r].Roads));
        // Every castle reachable, and every region one piece.
        for (var region = -1; region < map.RegionBonus.Length; region++)
        {
            var part = map.Lands.Where(l => region < 0 || l.Region == region).Select(l => l.Id).ToHashSet();
            var seen = new HashSet<int> { part.First() };
            var todo = new Queue<int>([part.First()]);
            while (todo.TryDequeue(out var at))
                foreach (var r in map.Lands[at].Roads) if (part.Contains(r) && seen.Add(r)) todo.Enqueue(r);
            Assert.Equal(part.Count, seen.Count);
        }
        Assert.All(map.RegionBonus, b => Assert.InRange(b, 1, 5));
    }

    [Fact]
    public void A_game_plays_on_the_map_it_was_given()
    {
        var g = new ConquestGame(People(3), Rules with { Map = "greece" }, 7, Now);
        Assert.Equal(23, g.Lands.Count);
        Assert.Equal("greece", g.ForPlayer("p0", Now).Map);
        Assert.Same(ConquestBoard.World, ConquestBoard.Get("no such map"));
    }

    [Fact]
    public void Every_castle_on_every_map_has_one_to_three_stars() =>
        Assert.All(ConquestBoard.Maps.SelectMany(m => m.Lands), l => Assert.InRange(l.Stars, 1, 3));

    [Fact]
    public void The_start_splits_castles_evenly_with_one_general_each()
    {
        var g = new ConquestGame(People(4), Rules, 7, Now);
        foreach (var p in People(4))
        {
            Assert.Equal(5, g.Lands.Count(l => l.Owner == p.Id));
            Assert.Single(g.Lands, l => l.Owner == p.Id && l.General);
            Assert.True(g.ArmiesFor(p.Id) >= 3); // 5 castles ÷ 3 is less than the least, plus any whole region
        }
        Assert.Single(g.Lands, l => l.Owner is null); // 21 castles, 4 players
    }

    [Fact]
    public void A_two_star_castle_holds_a_tie_and_falls_to_a_general()
    {
        // Castle 8 has 2 stars (+50%): 4 defenders are worth 6 attackers.
        var g = Board(2, (7, "p0", 10, false), (8, "p1", 4, false), (0, "p1", 1, true));
        g.Send("p0", Orders(g, "p0", 7, new ConquestMove(7, 8, 6)), Now);
        g.Send("p1", Orders(g, "p1", 0), Now);
        var battle = Assert.Single(g.ForPlayer("p0", Now).Battles);
        Assert.False(battle.Won);
        Assert.Equal((600, 600), (battle.Attack, battle.Defend));
        Assert.Equal("p1", g.Lands[8].Owner);

        var h = Board(2, (7, "p0", 10, true), (8, "p1", 4, false), (0, "p1", 1, true));
        h.Send("p0", Orders(h, "p0", 7, new ConquestMove(7, 8, 6, General: true)), Now);
        h.Send("p1", Orders(h, "p1", 0), Now);
        Assert.True(Assert.Single(h.ForPlayer("p0", Now).Battles).Won); // 750 against 600
        Assert.Equal(new ConquestLand("p0", 2, true), h.Lands[8]); // 6 × (1 − 600/750) = 1.2, rounded up
        Assert.False(h.Lands[7].General);
    }

    [Fact]
    public void Armies_out_attacking_do_not_defend_and_a_fallen_general_is_gone()
    {
        // p1 sends almost everything from 8 to 7; p0 takes 8, where p1's general stayed.
        var g = Board(2, (7, "p0", 6, false), (8, "p1", 6, true), (0, "p1", 1, false), (1, "p0", 1, true));
        g.Send("p0", Orders(g, "p0", 1, new ConquestMove(7, 8, 5)), Now);
        g.Send("p1", Orders(g, "p1", 0, new ConquestMove(8, 7, 5)), Now);
        Assert.Equal("p0", g.Lands[8].Owner); // 500 against 1 × 175
        Assert.Equal("p1", g.Lands[7].Owner); // one army stayed in 7: 500 against 1 × 175, 3 stars don't save it
        Assert.False(g.ForPlayer("p1", Now).HasGeneral);
    }

    [Fact]
    public void Of_two_attackers_the_stronger_fights_and_the_other_turns_back()
    {
        var g = Board(3, (4, "p0", 6, true), (8, "p1", 4, true), (6, null, 1, false), (0, "p2", 1, true));
        // Castle 9 is nobody's with 1 army; 6 and 8 both have roads to it.
        g.Send("p0", Orders(g, "p0", 4, new ConquestMove(4, 6, 5)), Now); // takes nobody's 6
        g.Send("p1", Orders(g, "p1", 8, new ConquestMove(8, 9, 3)), Now);
        g.Send("p2", Orders(g, "p2", 0), Now);
        Assert.Equal("p0", g.Lands[6].Owner);
        Assert.Equal("p1", g.Lands[9].Owner);

        var h = Board(2, (6, "p0", 5, false), (8, "p1", 5, false), (1, "p0", 1, true), (0, "p1", 1, true));
        h.Send("p0", Orders(h, "p0", 1, new ConquestMove(6, 9, 4)), Now);
        h.Send("p1", Orders(h, "p1", 0, new ConquestMove(8, 9, 3)), Now);
        Assert.Equal("p0", h.Lands[9].Owner); // 400 beat 300, then took nobody's castle: 400 against 1 × 140
        Assert.Equal(new ConquestLand("p1", 5, false), h.Lands[8]); // p1's 3 came home
    }

    [Fact]
    public void Orders_must_place_every_army_and_leave_one_home()
    {
        var g = Board(2, (7, "p0", 3, true), (8, "p1", 3, true));
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", new(ImmutableDictionary<int, int>.Empty.Add(7, 1), null, []), Now));
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", Orders(g, "p0", 7, new ConquestMove(7, 8, 6)), Now)); // 3 + 3, one stays
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", Orders(g, "p0", 7, new ConquestMove(7, 0, 1)), Now)); // no road
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", Orders(g, "p0", 8), Now)); // not mine
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", new(ImmutableDictionary<int, int>.Empty, 7, []), Now)); // has a general
    }

    [Fact]
    public void A_player_without_a_general_can_make_one()
    {
        var g = Board(2, (7, "p0", 3, false), (8, "p1", 3, true), (1, "p0", 3, false), (4, "p0", 3, false));
        Assert.False(g.ForPlayer("p0", Now).HasGeneral);
        Assert.Equal(3, g.ArmiesFor("p0"));
        Assert.Throws<ConquestRuleException>(() => g.Send("p0", new(ImmutableDictionary<int, int>.Empty, 7, []), Now)); // 3 < 5
    }

    [Fact]
    public void Time_up_settles_and_the_last_round_ends_the_game()
    {
        var g = Board(2, (7, "p0", 3, true), (8, "p1", 9, true));
        g.Send("p0", Orders(g, "p0", 7), Now);
        g.TimeUp(Now.AddSeconds(30)); // too early
        Assert.Equal(ConquestStage.Orders, g.Stage);
        g.TimeUp(Now.AddSeconds(Rules.Seconds));
        Assert.Equal(ConquestStage.Reveal, g.Stage);
        Assert.Equal(12, g.Lands[8].Armies); // p1 sent nothing: all on the general's castle
        for (var r = 1; r < Rules.Rounds; r++) { g.Next(Now); g.TimeUp(Now.AddSeconds(Rules.Seconds)); }
        g.Next(Now);
        Assert.Equal(ConquestStage.Ended, g.Stage);
        Assert.Equal("p1", Assert.Single(g.Winners)); // one castle each, more armies
    }
}
