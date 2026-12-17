using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class DoorsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static DoorsGame Started(int players, int rounds = 1)
    {
        var g = new DoorsGame(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", Lang.En)), new DoorsSettings(rounds));
        g.Begin(Now);
        return g;
    }

    private static DoorsView See(DoorsGame g, string me = "p0") => g.ForPlayer(me, Lang.En, Now);
    /// <summary>Each call is a minute after the one before.</summary>
    private static void TimePasses(DoorsGame g) => g.TimeUp(Now.AddMinutes(g.Turn));

    /// <summary>One door for each player still in, by their order; everyone says the first door before it.</summary>
    private static void Open(DoorsGame g, params int[] doors)
    {
        var standing = See(g).Pieces.Where(p => !p.Out).Select(p => p.PlayerId).ToList();
        foreach (var p in standing) g.Pick(p, g.Turn, 0, Now);
        Assert.Equal(DoorsPhase.Choosing, See(g).Phase);
        var turn = g.Turn;
        foreach (var (p, door) in standing.Zip(doors)) g.Pick(p, turn, door, Now);
    }

    [Fact]
    public void Everyone_sees_what_is_said_but_not_what_is_chosen()
    {
        var g = Started(3);
        g.Pick("p1", g.Turn, 2, Now);
        Assert.Equal(2, See(g).Pieces[1].Said);
        TimePasses(g);

        g.Pick("p1", g.Turn, 0, Now);
        Assert.Equal((2, null), (See(g).Pieces[1].Said, See(g).Pieces[1].Door));
        Assert.Null(See(g).MyPick);
        Assert.Equal(0, See(g, "p1").MyPick);

        g.Pick("p0", g.Turn, 0, Now);
        g.Pick("p2", g.Turn, 1, Now);
        Assert.Equal((2, 0), (See(g).Pieces[1].Said, See(g).Pieces[1].Door));
    }

    [Theory]
    [InlineData(new[] { 0, 0, 1, 2 }, new[] { 0 }, 2)]
    [InlineData(new[] { 0, 0, 1, 1, 2 }, new[] { 0, 1 }, 4)]
    [InlineData(new[] { 0, 0, 1, 1 }, new int[0], 0)] // it would be everyone
    [InlineData(new[] { 0, 1, 2 }, new int[0], 0)]
    [InlineData(new[] { 1, 1, 1 }, new int[0], 0)]
    public void The_fullest_doors_break_unless_that_is_everyone(int[] doors, int[] broken, int fell)
    {
        var g = Started(doors.Length);
        Open(g, doors);
        Assert.Equal(broken, See(g).Broken);
        Assert.Equal(fell, See(g).Pieces.Count(p => p.Fell));
        Assert.Equal(fell, See(g).OutIds.Length);
    }

    [Fact]
    public void Who_chooses_no_door_in_time_falls()
    {
        var g = Started(4);
        TimePasses(g);
        foreach (var p in new[] { "p0", "p1", "p2" }) g.Pick(p, g.Turn, 1, Now);
        TimePasses(g);
        Assert.Equal("p3", Assert.Single(See(g).OutIds));
        TimePasses(g);
        Assert.Equal(DoorsPhase.Talking, See(g).Phase);
    }

    [Fact]
    public void The_last_two_play_a_duel_and_change_places_until_one_falls()
    {
        var g = Started(4);
        Open(g, 0, 0, 1, 2);
        TimePasses(g);

        var v = See(g);
        Assert.Equal(DoorsPhase.Trapping, v.Phase);
        var (trapper, walker) = (v.TrapperId!, v.WalkerId!);
        Assert.Equal(["p2", "p3"], new[] { trapper, walker }.Order());
        Assert.Empty(See(g, walker).Options);
        g.Pick(trapper, g.Turn, 1, Now);

        Assert.Equal(DoorsPhase.Walking, See(g).Phase);
        Assert.Equal(1, Assert.Single(See(g, trapper).Broken));
        Assert.Empty(See(g, walker).Broken);
        Assert.Empty(See(g, "p0").Broken);
        g.Pick(trapper, g.Turn, 1, Now); // "this one is safe"
        Assert.Equal(1, See(g, walker).Pieces.Single(p => p.PlayerId == trapper).Said);
        g.Pick(walker, g.Turn, 2, Now);
        Assert.Equal(DoorsPhase.Open, See(g).Phase);
        Assert.Equal(2, See(g).OutIds.Length);
        TimePasses(g);

        Assert.Equal((walker, trapper), (See(g).TrapperId, See(g).WalkerId));
        g.Pick(walker, g.Turn, 0, Now);
        g.Pick(trapper, g.Turn, 0, Now);
        Assert.Equal(StandingStage.Result, g.Stage);
        Assert.Equal(walker, See(g).Scores[0].PlayerId);
        Assert.Equal([3, 2, 0, 0], See(g).Scores.Select(s => s.Points));
    }

    [Fact]
    public void Two_start_with_the_duel_and_who_is_behind_sets_the_trap_first()
    {
        var g = Started(2, rounds: 2);
        var first = See(g).TrapperId!;
        g.Pick(first, g.Turn, 0, Now);
        var walker = See(g).WalkerId!;
        g.Pick(walker, g.Turn, 0, Now);
        g.Next(Now);
        Assert.Equal(walker, See(g).TrapperId);

        TimePasses(g); // no trap in time: the one who should have set it falls
        Assert.Equal(1, See(g).Scores.Single(s => s.PlayerId == first).Round);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Someone_leaving_the_duel_ends_the_round(bool trapperLeaves)
    {
        var g = Started(3);
        g.Leave("p0", Now); // while they talk: the two who are left go on to the duel
        g.Pick("p1", g.Turn, 0, Now);
        g.Pick("p2", g.Turn, 0, Now);
        Assert.Equal(DoorsPhase.Trapping, See(g, "p1").Phase);
        var v = See(g, "p1");
        g.Leave(trapperLeaves ? v.TrapperId! : v.WalkerId!, Now);
        Assert.Equal(StandingStage.Ended, g.Stage);
    }

    [Fact]
    public void Someone_leaving_the_duel_of_a_bigger_game_gives_the_round_to_the_other()
    {
        var g = Started(4);
        Open(g, 0, 0, 1, 2);
        TimePasses(g);
        var left = See(g).TrapperId!;
        g.Leave(See(g).WalkerId!, Now);
        Assert.Equal(StandingStage.Result, g.Stage);
        Assert.Equal(left, See(g).Scores[0].PlayerId);
    }

    [Fact]
    public void A_round_always_ends()
    {
        var g = Started(3);
        for (var i = 0; i < DoorsGame.MaxOpenings; i++)
        {
            Open(g, 0, 1, 2);
            TimePasses(g);
        }
        Assert.Equal(StandingStage.Result, g.Stage);
        Assert.Equal([0, 0, 0], See(g).Scores.Select(s => s.Points));
    }
}
