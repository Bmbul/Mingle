using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class LightTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    // Green 1 to 5, red to 7, yellow to 8, green for good. A step is 0.8 seconds.
    private static readonly ImmutableArray<LightChange> Lights =
        [new(0, LightKind.Stop), new(1000, LightKind.Go), new(5000, LightKind.Stop), new(7000, LightKind.Fake), new(8000, LightKind.Go)];

    private static LightRun Runner(string id, params int[] log) => new(id, [.. log], 0, false, null);
    private static LightView Race(LightTwist? twist, params LightRun[] runs) => new(Lights, [.. runs], 10, 3, 500, 60_000, 0, twist is { } t ? [new(t, [])] : [], null, [], 0) { StepMs = 800 };
    private static LightSpot At(int ms, LightTwist? twist, params int[] log) => LightRace.At(Race(twist, Runner("a", log)), ms)[0];

    [Fact]
    public void Holding_runs_and_letting_go_stops()
    {
        Assert.Equal(0, At(1800, null).At);
        Assert.Equal(1, At(1800, null, 1000).At);
        Assert.True(At(1800, null, 1000).Running);
        Assert.Equal(2, At(4000, null, 1000, 2600).At);
        Assert.Equal(3, At(4000, null, 1000, 2600, 3200).At);
        Assert.False(At(3000, null, 1000, 2600, 3200).Running); // the second press is still to come
    }

    [Fact]
    public void Half_a_second_to_let_go_and_then_a_few_steps_back()
    {
        Assert.Equal((4.667, (int?)null), Place(At(6000, null, 1400, 5400))); // on red they only brake: 0.4 seconds are a sixth of a step
        Assert.False(At(5100, null, 1400).Running);
        Assert.Equal((1.708, (int?)5500), Place(At(6000, null, 1400))); // 4.708 steps, and 3 back
        // Caught, they stand until they press again, though the light is green.
        Assert.Equal(1.708, At(9000, null, 1400).At, 3);
        Assert.Equal(2.708, At(9000, null, 1400, 8100, 8200).At, 3);
        Assert.Equal((0, (int?)6000), Place(At(6500, null, 6000))); // pressed on red
        Assert.Equal(0, At(1800, null, 500).At); // before the first green
        Assert.Equal(1, At(8000, null, 7200).At); // yellow stops nobody

        static (double, int?) Place(LightSpot s) => (Math.Round(s.At, 3), s.CaughtAt);
    }

    [Fact]
    public void Others_stop_on_red_and_look_caught_only_when_no_press_came_for_a_while()
    {
        LightSpot Shown(int ms, params int[] log) => LightRace.At(LightRace.Shown(Race(null, Runner("a", log)), ms, 700), ms)[0];

        Assert.Equal(2, Shown(2600, 1000).At); // no delay on green
        Assert.Equal((4.708, null, false), (Math.Round(Shown(6100, 1400).At, 3), Shown(6100, 1400).CaughtAt, Shown(6100, 1400).Running));
        Assert.Equal(5500, Shown(6300, 1400).CaughtAt);
        Assert.Equal(4.667, Shown(6300, 1400, 5400).At, 3);
    }

    [Fact]
    public void The_finish_is_timed_to_the_millisecond_and_nobody_is_caught_after_it()
    {
        var log = new[] { 1000, 5000, 8000 };
        Assert.Null(At(11_999, null, log).FinishedAt);
        Assert.Equal(12_000, At(60_000, null, log).FinishedAt);
        Assert.Equal((10, false), (At(60_000, null, log).At, At(60_000, null, log).Running));
    }

    [Fact]
    public void Told_to_stay_they_stand_still_and_then_run_if_they_hold()
    {
        LightSpot Stay(int ms, int until, params int[] log) => LightRace.At(Race(LightTwist.Stay, Runner("a", log) with { StayUntil = until }), ms)[0];

        Assert.Equal((0, false), (Stay(2900, 3000, 1000).At, Stay(2900, 3000, 1000).Running));
        Assert.Equal((1, true), (Stay(3800, 3000, 1000).At, Stay(3800, 3000, 1000).Running));
        Assert.Null(Stay(3800, 3000, 500).CaughtAt); // pressing too early does no harm
        Assert.Equal(6000, Stay(6100, 6000, 1000).CaughtAt); // it ends on red, and they still hold
        Assert.Equal(1, Stay(8800, 6000, 1000, 5200, 8000).At);
    }

    [Fact]
    public void The_twists_change_the_race()
    {
        Assert.Equal(0, At(6000, LightTwist.Heavy, 1400).At);

        var race = Race(LightTwist.Chain, Runner("a", 1000) with { TiedTo = "b" }, Runner("b", 1000, 5000) with { TiedTo = "a" }, Runner("c", 1000, 5000));
        Assert.Equal([2.208, 2, 5], LightRace.At(race, 6000).Select(s => Math.Round(s.At, 3)));
        Assert.Equal([5500, 5500, null], LightRace.At(race, 6000).Select(s => s.CaughtAt));

        Assert.Equal(2, LightRace.At(Race(LightTwist.Weight, Runner("a", 1000) with { Slow = true }), 2920)[0].At, 3);
        Assert.Equal(-3, LightRace.At(Race(null, Runner("a", 5600) with { Start = -3 }), 6000)[0].At); // never behind their own start
    }

    private static LightGame Started(int players, int rounds = 3, bool bots = false)
    {
        var g = new LightGame(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", Lang.En, bots && i > 0)), new LightSettings(rounds), seed: 4);
        g.Begin(Now);
        return g;
    }

    private static LightView See(LightGame g, DateTimeOffset? at = null) => g.ForPlayer("p0", Lang.En, at ?? Now);

    /// <summary>Runs on every green until the finish, starting this long after it turns green.</summary>
    private static ImmutableArray<int> Perfect(LightView v, int startLate = 0)
    {
        var log = new List<int>();
        for (var i = 1; i < v.Lights.Length; i++)
        {
            if (v.Lights[i].Kind == LightKind.Stop) log.Add(v.Lights[i].At);
            else if (v.Lights[i - 1].Kind == LightKind.Stop) log.Add(v.Lights[i].At + startLate);
        }
        return [.. log];
    }

    /// <summary>What a phone would send: the presses made by this moment.</summary>
    private static void Send(LightGame g, string who, ImmutableArray<int> log, int ms) =>
        g.Run(who, g.Turn, [.. log.Where(t => t <= ms)], Now.AddMilliseconds(ms));

    private static int FinishOf(LightView v, ImmutableArray<int> log, string who = "p0") =>
        LightRace.At(v with { Runs = [.. v.Runs.Select(r => r.PlayerId == who ? r with { Log = log } : r)] }, v.EndsAt).First(s => s.PlayerId == who).FinishedAt!.Value;

    /// <summary>A round this player wins, the others doing nothing; the time after it.</summary>
    private static DateTimeOffset Win(LightGame g, string who, DateTimeOffset from)
    {
        var v = See(g, from);
        g.Run(who, g.Turn, [.. Perfect(v).Where(t => t < FinishOf(v, Perfect(v), who))], from.AddMilliseconds(v.EndsAt));
        var over = from.AddMilliseconds(v.EndsAt + 4000);
        g.TimeUp(over);
        Assert.Equal(StandingStage.Result, g.Stage);
        return over;
    }

    [Fact]
    public void Places_give_points_by_who_is_behind_and_time_ends_the_race()
    {
        var g = Started(4);
        var v = See(g);
        Send(g, "p2", Perfect(v), v.EndsAt); // at the finish
        Send(g, "p0", [v.Lights[1].At, v.Lights[1].At + 800], v.EndsAt); // a step
        g.TimeUp(Now.AddMilliseconds(v.EndsAt)); // some presses may still be on the way
        Assert.Equal(StandingStage.Playing, g.Stage);
        g.TimeUp(Now.AddMilliseconds(v.EndsAt + 4000));
        Assert.Equal(StandingStage.Result, g.Stage);
        Assert.Equal([("p2", 3), ("p0", 2), ("p1", 0), ("p3", 0)], See(g).Scores.Select(s => (s.PlayerId, s.Round)));
        Assert.Equal(["p0", "p1", "p3"], See(g).OutIds.ToArray());
        Assert.Equal("p2", See(g).ChooserId);
    }

    [Fact]
    public void A_slow_connection_loses_nothing()
    {
        var g = Started(2);
        var v = See(g);
        var (quick, slow) = (Perfect(v), Perfect(v, 100)); // p1 is behind by 100 ms on each green
        var finish = FinishOf(v, quick);
        Assert.True(finish < FinishOf(v, slow));

        // p0's phone has everything 2.5 seconds later: its race starts later, and its presses take time to come.
        const int lag = 2500;
        foreach (var (ms, who) in quick.Select(t => (t + lag, "p0")).Concat(slow.Select(t => (t, "p1"))).Where(x => x.Item1 < finish + lag).Order())
        {
            g.TimeUp(Now.AddMilliseconds(ms));
            g.Run(who, g.Turn, [.. (who == "p0" ? quick : slow).Where(t => t <= ms - (who == "p0" ? lag : 0))], Now.AddMilliseconds(ms));
            var caught = LightRace.At(See(g, Now.AddMilliseconds(ms)), ms - (who == "p0" ? lag : 0)).First(s => s.PlayerId == who).CaughtAt;
            Assert.Null(caught); // however late it came, it was let go in time
        }
        g.TimeUp(Now.AddMilliseconds(finish + 2000)); // p1 is across by now, but p0's last presses may be on the way
        Assert.Equal(StandingStage.Playing, g.Stage);
        g.TimeUp(Now.AddMilliseconds(finish + lag + 600));
        Assert.Equal("p0", See(g).ChooserId);
    }

    [Fact]
    public void A_lost_press_comes_with_the_next_one_and_nobody_presses_ahead_or_rewrites_the_past()
    {
        var g = Started(2);
        g.Run("p0", g.Turn, [4000, 5000, 6000], Now.AddSeconds(6));
        Assert.Equal([4000, 5000, 6000], See(g).Runs[0].Log.ToArray());
        g.Run("p0", g.Turn, [4000], Now.AddSeconds(7)); // an old message
        g.Run("p0", g.Turn, [4000, 4500, 6000, 6500], Now.AddSeconds(7));
        g.Run("p0", g.Turn + 1, [4000, 5000, 6000, 6500], Now.AddSeconds(7));
        Assert.Equal([4000, 5000, 6000], See(g).Runs[0].Log.ToArray());
        Assert.Throws<StandingRuleException>(() => g.Run("p0", g.Turn, [4000, 5000, 6000, 9000], Now.AddSeconds(7)));
        Assert.Throws<StandingRuleException>(() => g.Run("p0", g.Turn, [4000, 5000, 6000, 5500], Now.AddSeconds(7)));
        Assert.Throws<StandingRuleException>(() => g.Run("p1", g.Turn, [-1], Now.AddSeconds(7)));
    }

    [Fact]
    public void The_winner_picks_one_of_five_for_the_next_round_and_starts_it_behind()
    {
        var g = Started(3);
        var over = Win(g, "p1", Now);
        var v = See(g, over);
        Assert.True(v.Choosing);
        Assert.Equal((5, 15), (v.Twists.Length, v.ChooseSeconds));
        Assert.Throws<StandingRuleException>(() => g.Next(over));

        foreach (var twist in v.Twists)
        {
            var n = LightGame.Targets(twist);
            Assert.Throws<StandingRuleException>(() => g.Choose("p0", twist, [.. new[] { "p0", "p2" }.Take(n)])); // not the winner
            Assert.Throws<StandingRuleException>(() => g.Choose("p1", twist, n == 0 ? ["p0"] : [.. new[] { "p0", "p2" }.Take(3 - n)]));
            if (n > 0) Assert.Throws<StandingRuleException>(() => g.Choose("p1", twist, [.. new[] { "p1", "p2" }.Take(n)])); // on themselves
        }

        var pick = v.Twists.First(t => LightGame.Targets(t) > 0);
        Assert.Equal("p2", v.AheadId); // level with p0, and after them by turns
        if (LightGame.Targets(pick) == 1) Assert.Throws<StandingRuleException>(() => g.Choose("p1", pick, ["p2"]));
        ImmutableArray<string> on = [.. new[] { "p0", "p2" }.Take(LightGame.Targets(pick))];
        g.Choose("p1", pick, on);
        Assert.Throws<StandingRuleException>(() => g.Choose("p1", pick, on)); // once
        Assert.False(See(g).Choosing);
        Assert.Equal(pick, See(g).Picks.Single().Twist);
        g.Next(over);
        v = See(g, over);
        Assert.Equal((pick, 2), (v.Picks.Single().Twist, v.Round));
        Assert.Equal(on, v.Picks[0].Ids.ToArray());
        Assert.Equal([0, -LightGame.WinnerBehind, LightGame.LastAhead], v.Runs.Select(r => r.Start));
        Assert.Equal(pick == LightTwist.Weight ? 1 : 0, v.Runs.Count(r => r.Slow));
        Assert.Equal(pick == LightTwist.Chain ? "p2" : null, v.Runs[0].TiedTo);
        Assert.Equal(pick == LightTwist.Stay ? v.Lights[1].At + 4000 : 0, v.Runs[0].StayUntil);

        // The same one is not offered twice in a row, and after the last round there is nothing to decide.
        over = Win(g, "p2", over);
        Assert.Equal(5, See(g).Twists.Length);
        Assert.DoesNotContain(pick, See(g).Twists);
        Assert.Throws<StandingRuleException>(() => g.Choose("p2", pick, on));
        g.TimeUp(over.AddSeconds(5));
        Assert.True(See(g).Choosing);
        g.TimeUp(over.AddSeconds(15)); // out of time: anything
        var any = See(g).Picks.Single();
        Assert.Contains(any.Twist, See(g).Twists);
        Assert.Equal(LightGame.Targets(any.Twist), any.Ids.Length);
        g.Next(over);
        over = Win(g, "p0", over);
        Assert.Null(See(g).ChooserId);
        g.Next(over);
        Assert.Equal(StandingStage.Ended, g.Stage);
    }

    [Fact]
    public void From_four_players_on_the_winner_picks_two_and_both_count()
    {
        var g = Started(4);
        var over = Win(g, "p1", Now);
        Assert.Equal(2, See(g).ToPick);
        void Pick(LightTwist t) => g.Choose("p1", t, [.. See(g).PlayerIds.Where(p => p != "p1" && p != See(g).AheadId).Take(LightGame.Targets(t))]);
        var (first, second) = (See(g).Twists[0], See(g).Twists[^1]);
        Pick(first);
        Assert.True(See(g).Choosing);
        Assert.Throws<StandingRuleException>(() => Pick(first));
        Assert.Throws<StandingRuleException>(() => g.Next(over));
        Pick(second);
        Assert.False(See(g).Choosing);
        g.Next(over);
        Assert.True(See(g, over).Has(first) && See(g, over).Has(second));

        // Neither comes again at once; out of time, the missing one is picked for them.
        over = Win(g, "p1", over);
        Assert.DoesNotContain(first, See(g).Twists);
        Assert.DoesNotContain(second, See(g).Twists);
        var one = See(g).Twists[0];
        Pick(one);
        g.TimeUp(over.AddSeconds(15));
        Assert.Equal(2, See(g).Picks.Select(p => p.Twist).Distinct().Count());
        Assert.Equal(one, See(g).Picks[0].Twist);
    }

    [Fact]
    public void Who_is_behind_can_come_back()
    {
        var g = new LightGame(Enumerable.Range(0, 3).Select(i => new Player($"p{i}", "P", Lang.En)), new LightSettings(2, Twists: false), seed: 4);
        g.Begin(Now);
        var v = See(g);
        Send(g, "p2", [v.Lights[1].At, v.Lights[1].At + 800], v.EndsAt); // a step, and p0 none
        var over = Win(g, "p1", Now);
        Assert.Equal([("p1", 2), ("p2", 1), ("p0", 0)], See(g).Scores.Select(s => (s.PlayerId, s.Points)));
        Assert.Equal("p0", See(g).AheadId);
        g.Next(over);
        Assert.Equal([3, 0, 0], See(g, over).Runs.Select(r => r.Start));
        Win(g, "p0", over); // twice two points
        Assert.Equal(("p0", 4, 4), See(g).Scores.Select(s => (s.PlayerId, s.Points, s.Round)).First());

        Assert.False(See(Started(2)).HeadStart);
    }

    [Fact]
    public void Two_players_are_never_chained_and_the_choice_does_not_wait_for_someone_who_left()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var two = new LightGame([new("p0", "A", Lang.En), new("p1", "B", Lang.En)], new LightSettings(), seed: seed);
            two.Begin(Now);
            Win(two, "p1", Now);
            Assert.Equal(5, See(two).Twists.Length);
            Assert.DoesNotContain(LightTwist.Chain, See(two).Twists);
            Assert.DoesNotContain(LightTwist.Stay, See(two).Twists);
        }

        var g = Started(3);
        var over = Win(g, "p1", Now);
        g.Leave("p1", over);
        Assert.False(See(g).Choosing);
        g.Next(over);
        Assert.Equal(["p0", "p2"], See(g, over).Runs.Select(r => r.PlayerId));
    }

    [Fact]
    public void Yellow_lights_come_only_when_picked_and_every_race_has_lights_to_its_end()
    {
        var v = See(Started(2));
        Assert.DoesNotContain(v.Lights, l => l.Kind == LightKind.Fake);
        Assert.Equal((0, LightKind.Stop), (v.Lights[0].At, v.Lights[0].Kind));
        Assert.True(v.Lights[^1].At >= v.EndsAt);
        Assert.Equal(v.Lights.Select(l => l.At).Order(), v.Lights.Select(l => l.At));
        Assert.All(Enumerable.Range(0, v.Lights.Length - 1).Where(i => v.Lights[i].Kind == LightKind.Stop), i => Assert.True(v.Lights[i + 1].At - v.Lights[i].At > v.GraceMs));
    }

    [Fact]
    public void A_race_among_bots_is_not_waited_for()
    {
        var g = Started(4, bots: true);
        var v = See(g);
        g.Run("p1", g.Turn, Perfect(v), Now); // bots send the whole race at once
        Send(g, "p0", Perfect(v), v.EndsAt);
        g.TimeUp(Now.AddMilliseconds(FinishOf(v, Perfect(v)) + 4000));
        Assert.Equal(StandingStage.Result, g.Stage);
    }
}
