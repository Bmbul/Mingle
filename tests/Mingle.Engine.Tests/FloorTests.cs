namespace Mingle.Engine.Tests;

public class FloorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 21, 0, 0, TimeSpan.Zero);

    private static FloorGame Start(int players, int floors = 1)
    {
        var g = new FloorGame(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", Lang.En)), new FloorSettings(floors));
        g.Begin(Now);
        return g;
    }

    private static FloorView See(FloorGame g, string me = "p0") => g.ForPlayer(me, Lang.En, Now);
    private static int At(FloorGame g, string id) => See(g).Pieces.Single(p => p.PlayerId == id).Tile;
    private static bool Out(FloorGame g, string id) => See(g).Pieces.Single(p => p.PlayerId == id).Out;
    private static void Go(FloorGame g, params (string Id, int Tile)[] picks)
    {
        var turn = g.Turn;
        foreach (var (id, tile) in picks) g.Pick(id, turn, tile, Now);
    }

    [Theory]
    [InlineData(2), InlineData(3), InlineData(6), InlineData(10)]
    public void Everyone_starts_on_their_own_tile_with_somewhere_to_go(int players)
    {
        var g = Start(players);
        Assert.Equal(players, See(g).Pieces.Select(p => p.Tile).Distinct().Count());
        Assert.All(See(g).Pieces, p => Assert.NotEmpty(See(g, p.PlayerId).Options));
    }

    [Fact]
    public void Everyone_moves_at_once_and_the_tiles_they_left_fall()
    {
        var g = Start(2); // 7 × 7: p0 at 0, p1 at 48
        Go(g, ("p0", 8));
        Assert.Equal(0, At(g, "p0")); // waits for the other
        Assert.Null(See(g, "p1").MyPick);
        Go(g, ("p0", 1), ("p1", 40)); // a changed mind counts
        Assert.Equal((1, 40), (At(g, "p0"), At(g, "p1")));
        Assert.Equal([0, 48], Enumerable.Range(0, 49).Where(t => !See(g).Tiles[t]));
        Assert.Equal(2, g.Turn);
    }

    [Fact]
    public void Two_on_one_tile_break_it_and_stay()
    {
        var g = Start(2);
        Go(g, ("p0", 8), ("p1", 40));
        Go(g, ("p0", 16), ("p1", 32));
        Go(g, ("p0", 24), ("p1", 24));
        Assert.Equal((16, 32), (At(g, "p0"), At(g, "p1")));
        Assert.False(See(g).Tiles[24]);
        Assert.True(See(g).Tiles[16]);
        Assert.All(See(g).Pieces, p => Assert.Equal((false, (int?)24), (p.Out, p.Bump)));
    }

    [Fact]
    public void Only_a_free_tile_next_to_you_and_only_this_turn()
    {
        var g = Start(2);
        Assert.Throws<StandingRuleException>(() => g.Pick("p0", g.Turn, 2, Now));
        Assert.Throws<StandingRuleException>(() => g.Pick("p0", g.Turn, 0, Now));
        Assert.Throws<StandingRuleException>(() => g.Pick("nobody", g.Turn, 1, Now));
        g.Pick("p0", g.Turn - 1, 1, Now); // late: dropped
        Assert.Null(See(g).MyPick);
    }

    [Fact]
    public void Who_does_not_pick_in_time_falls_and_the_other_gets_the_point()
    {
        var g = Start(2);
        Go(g, ("p0", 1));
        g.TimeUp(Now.AddSeconds(3)); // too early
        Assert.Equal(StandingStage.Playing, g.Stage);
        g.TimeUp(Now.AddSeconds(10));
        Assert.True(Out(g, "p1"));
        Assert.Equal(StandingStage.Result, g.Stage);
        g.Next(Now);
        Assert.Equal("p0", Assert.Single(g.Winners));
        Assert.Equal([("p0", 1), ("p1", 0)], See(g).Scores.Select(s => (s.PlayerId, s.Points)));
    }

    [Fact]
    public void All_falling_together_is_a_draw()
    {
        var g = Start(3);
        g.TimeUp(Now.AddSeconds(10));
        g.Next(Now);
        Assert.Equal(StandingStage.Ended, g.Stage);
        Assert.Empty(g.Winners);
    }

    [Fact]
    public void Who_is_out_breaks_the_tile_most_of_them_tapped_unless_someone_stands_there()
    {
        var g = Start(4); // 8 × 9: p0 and p1 in the top corners
        Go(g, ("p0", 9), ("p1", 14));
        g.TimeUp(Now.AddSeconds(10));
        Assert.True(Out(g, "p2") && Out(g, "p3"));
        Assert.DoesNotContain(9, See(g, "p2").Options);
        Go(g, ("p2", 21), ("p3", 21), ("p0", 17), ("p1", 13));
        Assert.False(See(g).Tiles[21]);
        Assert.Equal(21, See(g).Crack);
        Go(g, ("p2", 10), ("p3", 20), ("p0", 10), ("p1", 12)); // equal taps: the first one, but p0 got there
        Assert.True(See(g).Tiles[10] && See(g).Tiles[20]);
        Assert.Null(See(g).Crack);
        Assert.False(Out(g, "p0"));
    }

    [Fact]
    public void With_no_tile_left_around_you_you_fall()
    {
        var g = Start(2);
        // p1 breaks everything around the bottom left corner (42) and then steps into it, while p0 walks along the top.
        foreach (var (p0, p1) in new[] { (1, 47), (2, 46), (3, 45), (4, 44), (5, 43), (6, 36), (13, 35), (12, 42) }) Go(g, ("p0", p0), ("p1", p1));
        Assert.True(Out(g, "p1"));
        Assert.False(Out(g, "p0"));
        Assert.Equal(StandingStage.Result, g.Stage);
    }

    [Fact]
    public void Who_leaves_holds_nobody_up_and_one_alone_ends_it()
    {
        var g = Start(3, floors: 2);
        Go(g, ("p0", See(g).Options[0]), ("p1", See(g, "p1").Options[0]));
        g.Leave("p2", Now);
        Assert.Equal(2, g.Turn); // it was the last one to wait for
        g.TimeUp(Now.AddSeconds(10));
        g.Next(Now);
        Assert.Equal(["p0", "p1"], See(g).Pieces.Select(p => p.PlayerId).AsEnumerable());
        Go(g, ("p0", See(g).Options[0]), ("p1", See(g, "p1").Options[0]));
        Assert.Equal(4, g.Turn);
        g.Leave("p1", Now);
        Assert.Equal(StandingStage.Ended, g.Stage);
    }

    private static Card Question(string id, CardKind kind) =>
        new(id, kind.Id, 1, [], System.Collections.Immutable.ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Q {id}")));

    /// <summary>p0 is the last one standing of three, with these questions to ask.</summary>
    private static FloorGame Won(params Card[] cards)
    {
        var g = new FloorGame(Enumerable.Range(0, 3).Select(i => new Player($"p{i}", $"P{i}", Lang.En)), new FloorSettings(2), cards);
        g.Begin(Now);
        Go(g, ("p0", See(g).Options[0]));
        g.TimeUp(Now.AddSeconds(10));
        return g;
    }

    [Fact]
    public void The_last_one_standing_asks_and_a_skipped_question_gives_them_a_point()
    {
        var g = Won([.. Enumerable.Range(0, 5).Select(i => Question($"q{i}", CardKinds.OpenQuestion)), Question("vote", CardKinds.MostLikelyTo)]);
        Assert.Equal(StandingStage.Asking, g.Stage);
        Assert.Equal(3, See(g).Offer.Length);
        Assert.Empty(See(g, "p1").Offer); // a surprise for the others
        Assert.Throws<StandingRuleException>(() => g.Ask("p1", 0, "p0"));
        Assert.Throws<StandingRuleException>(() => g.Ask("p0", 0, "p0"));
        Assert.Throws<StandingRuleException>(() => g.Ask("p0", 3, "p1"));
        var text = See(g).Offer[1];
        g.Ask("p0", 1, "p2");
        Assert.Equal((text.Text, "p2"), (See(g, "p1").Question!.Text, See(g, "p1").TargetId));
        Assert.Throws<StandingRuleException>(() => g.Answered("p1", false, Now));
        Assert.Throws<StandingRuleException>(() => g.Answered("p0", true, Now)); // only the one asked can skip
        g.Answered("p2", true, Now);
        Assert.Equal((StandingStage.Result, 3), (g.Stage, See(g).Scores[0].Points));
        Assert.Single(g.PlayedCardIds);

        // The next floor offers the others first, and nothing asked already.
        g.Next(Now);
        Go(g, ("p1", See(g, "p1").Options[0]));
        g.TimeUp(Now.AddSeconds(10));
        Assert.Equal("p1", See(g).AskerId);
        Assert.DoesNotContain(text.Text, See(g, "p1").Offer.Select(o => o.Text));
        g.Ask("p1", 0, "p0");
        g.Answered("p1", false, Now);
        Assert.Equal(2, See(g).Scores.Single(s => s.PlayerId == "p1").Points);
    }

    [Fact]
    public void Bots_neither_ask_nor_get_a_question()
    {
        FloorGame Start(params string[] bots)
        {
            var g = new FloorGame(Enumerable.Range(0, 3).Select(i => new Player($"p{i}", $"P{i}", Lang.En, bots.Contains($"p{i}"))), new FloorSettings(1), [Question("q", CardKinds.OpenQuestion)]);
            g.Begin(Now);
            Go(g, ("p0", See(g).Options[0])); // the others do not move, and fall
            g.TimeUp(Now.AddSeconds(60));
            return g;
        }
        var won = Start("p0"); // a bot won: of the two people one asks the other
        Assert.Equal(StandingStage.Asking, won.Stage);
        var (asker, other) = See(won).AskerId == "p1" ? ("p1", "p2") : ("p2", "p1");
        Assert.Equal(asker, See(won).AskerId);
        Assert.Throws<StandingRuleException>(() => won.Ask(asker, 0, "p0"));
        won.Leave(other, Now); // nobody left to ask
        Assert.Equal(StandingStage.Result, won.Stage);
        Assert.Equal((StandingStage.Result, false), (Start("p1", "p2") is var alone ? alone.Stage : default, See(alone).Talk)); // one person
    }

    [Fact]
    public void When_the_last_ones_fall_together_they_take_turns_asking()
    {
        var g = new FloorGame(Enumerable.Range(0, 2).Select(i => new Player($"p{i}", $"P{i}", Lang.En)), new FloorSettings(3),
            Enumerable.Range(0, 9).Select(i => Question($"q{i}", CardKinds.OpenQuestion)));
        g.Begin(Now);
        g.TimeUp(Now.AddSeconds(60)); // nobody moved
        var first = See(g).AskerId!;
        var other = first == "p0" ? "p1" : "p0";
        g.Ask(first, 0, other);
        g.Answered(other, true, Now); // a point more, and it has asked already
        g.Next(Now);
        g.TimeUp(Now.AddSeconds(60));
        Assert.Equal((StandingStage.Asking, other), (g.Stage, See(g).AskerId));
    }

    [Fact]
    public void Without_questions_or_without_the_one_who_asks_the_game_goes_on()
    {
        Assert.Equal(StandingStage.Result, Won(Question("vote", CardKinds.MostLikelyTo)).Stage);
        var asker = Won(Question("q", CardKinds.OpenQuestion));
        asker.Leave("p0", Now);
        Assert.Equal(StandingStage.Result, asker.Stage);
        var target = Won(Question("q", CardKinds.OpenQuestion));
        target.Ask("p0", 0, "p1");
        target.Leave("p1", Now);
        Assert.Equal(StandingStage.Result, target.Stage);
    }

    [Theory]
    [InlineData(2), InlineData(5), InlineData(10)]
    public void Every_floor_ends_whatever_people_tap(int players)
    {
        var random = new Random(players);
        var g = Start(players, floors: 3);
        while (g.Stage != StandingStage.Ended)
        {
            if (g.Stage == StandingStage.Result) { g.Next(Now); continue; }
            Assert.True(g.Turn <= 3 * 88);
            foreach (var p in See(g).Pieces.OrderBy(p => p.Out ? 0 : 1)) // who is out taps first
                if (g.ForPlayer(p.PlayerId, Lang.En, Now) is { Stage: StandingStage.Playing, Options: { Length: > 0 } o, Turn: var t } && t == g.Turn) g.Pick(p.PlayerId, t, o[random.Next(o.Length)], Now);
        }
        Assert.Equal(3, g.Round);
    }
}
