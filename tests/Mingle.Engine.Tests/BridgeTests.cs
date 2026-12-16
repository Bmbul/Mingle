using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class BridgeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private static BridgeGame Started(int players, int rounds = 1, int seed = 1)
    {
        var g = new BridgeGame(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", Lang.En)), new BridgeSettings(rounds), seed: seed);
        g.Begin(Now);
        return g;
    }

    private static BridgeView See(BridgeGame g, string me = "p0") => g.ForPlayer(me, Lang.En, Now);
    /// <summary>Each call is a minute after the one before.</summary>
    private static void TimePasses(BridgeGame g) => g.TimeUp(Now.AddMinutes(g.Turn));
    private static int Wrong(BridgeGame g) => See(g).Options.First(t => t != g.SafeTile);

    /// <summary>One step: these players go wrong, the rest of those standing go right.</summary>
    private static void Step(BridgeGame g, params string[] wrong)
    {
        var (turn, safe, v) = (g.Turn, g.SafeTile, See(g));
        var bad = Enumerable.Range(v.Row * v.Columns, v.Columns).First(t => t != safe);
        foreach (var p in v.Pieces.Where(p => !p.Out)) g.Pick(p.PlayerId, turn, wrong.Contains(p.PlayerId) ? bad : safe, Now);
    }

    [Fact]
    public void The_path_is_shown_then_hidden_from_those_who_cross_but_not_from_those_who_fell()
    {
        var g = Started(3);
        Assert.Equal(BridgePhase.Showing, See(g).Phase);
        Assert.Empty(See(g).Options);
        var path = See(g).Path;
        Assert.DoesNotContain(-1, path);

        TimePasses(g);
        Assert.Equal(BridgePhase.Crossing, See(g).Phase);
        Assert.All(See(g).Path, c => Assert.Equal(-1, c));
        Assert.All(See(g, "stranger").Path, c => Assert.Equal(-1, c));

        Step(g, "p2");
        Assert.Equal([path[0], -1], See(g).Path.Take(2)); // only what is behind
        Assert.Equal(path.ToArray(), See(g, "p2").Path.ToArray());
        Assert.Empty(See(g, "p2").Options);
        Assert.Equal("p2", Assert.Single(See(g).OutIds));
        Assert.Single(See(g).Broken);
    }

    [Fact]
    public void Nobody_moves_before_everyone_has_picked_and_not_picking_in_time_is_a_fall()
    {
        var g = Started(3);
        TimePasses(g);
        var turn = g.Turn;
        g.Pick("p0", turn, Wrong(g), Now);
        g.Pick("p0", turn, g.SafeTile, Now); // changed their mind
        g.Pick("p1", turn, g.SafeTile, Now);
        Assert.Equal(0, See(g).Row);
        g.TimeUp(Now.AddSeconds(1)); // too early
        Assert.Equal(0, See(g).Row);
        TimePasses(g);
        Assert.Equal((1, "p2"), (See(g).Row, Assert.Single(See(g).OutIds)));
        g.Pick("p0", turn, g.SafeTile, Now); // a late tap for the old turn
        Assert.Null(See(g).MyPick);
        Assert.Throws<StandingRuleException>(() => g.Pick("p0", g.Turn, 0, Now)); // a row behind
    }

    [Fact]
    public void Who_crosses_goes_on_to_a_longer_bridge_and_the_last_one_standing_wins()
    {
        var g = Started(3);
        TimePasses(g);
        Step(g, "p2");
        while (See(g).Phase == BridgePhase.Crossing) Step(g);
        Assert.Equal((BridgePhase.Across, 1, 10), (See(g).Phase, See(g).Bridge, See(g).Rows));
        TimePasses(g);
        Assert.Equal((BridgePhase.Showing, 2, 11), (See(g).Phase, See(g).Bridge, See(g).Rows));
        Assert.All(See(g).Pieces, p => Assert.Null(p.Tile));
        TimePasses(g);
        Step(g, "p1");
        Assert.Equal(StandingStage.Result, g.Stage);
        g.Next(Now);
        Assert.Equal("p0", Assert.Single(See(g).Winners));
        Assert.Equal([("p0", 2), ("p1", 1), ("p2", 0)], See(g).Scores.Select(s => (s.PlayerId, s.Points)));
    }

    [Fact]
    public void A_round_ends_even_when_nobody_ever_falls()
    {
        var g = Started(2, rounds: 2);
        for (var i = 0; i < 200 && g.Stage == StandingStage.Playing; i++)
            if (See(g).Phase == BridgePhase.Crossing) Step(g); else TimePasses(g);
        Assert.Equal((StandingStage.Result, BridgeGame.MaxBridges), (g.Stage, See(g).Bridge));
        Assert.All(See(g).Scores, s => Assert.Equal(0, s.Points));
        g.Next(Now);
        Assert.Equal((StandingStage.Playing, 1, 2), (g.Stage, See(g).Bridge, See(g).Round));
    }

    [Fact]
    public void Leaving_does_not_hold_the_others_up_or_skip_the_path()
    {
        var g = Started(3);
        g.Leave("p2", Now);
        Assert.Equal(BridgePhase.Showing, See(g).Phase);
        TimePasses(g);
        g.Pick("p0", g.Turn, g.SafeTile, Now);
        g.Pick("p1", g.Turn, g.SafeTile, Now);
        Assert.Equal(1, See(g).Row);
        g.Leave("p1", Now);
        Assert.Equal(StandingStage.Ended, g.Stage);
    }
}
