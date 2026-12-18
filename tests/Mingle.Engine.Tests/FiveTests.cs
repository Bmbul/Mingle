using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class FiveTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static FiveGame Started(int rounds = 3, int size = 25)
    {
        var g = new FiveGame([new("p0", "P0", Lang.En), new("p1", "P1", Lang.En)], new FiveSettings(rounds, Size: size));
        g.Begin(Now);
        return g;
    }

    private static FiveView See(FiveGame g) => g.ForPlayer("p0", Lang.En, Now);
    private static void Put(FiveGame g, int x, int y) => g.Pick(See(g).TurnId!, g.Turn, y * See(g).Size + x, Now);

    /// <summary>Whoever's move it is gets five in a line; the other plays far away. The last two marks are the ends of a gap.</summary>
    private static string Win(FiveGame g, int x = 3, int y = 10, int dx = 1, int dy = 0)
    {
        var winner = See(g).TurnId!;
        foreach (var i in new[] { 0, 1, 4, 3, 2 })
        {
            Put(g, x + i * dx, y + i * dy);
            if (i != 2) Put(g, 24 - i * 2, 24 - i % 2);
        }
        return winner;
    }

    [Theory]
    [InlineData(3, 10, 1, 0)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(4, 0, -1, 1)]
    public void Five_in_any_direction_wins_the_round(int x, int y, int dx, int dy)
    {
        var g = Started();
        var winner = Win(g, x, y, dx, dy);
        Assert.Equal(StandingStage.Result, See(g).Stage);
        Assert.Equal(5, See(g).Line.Length);
        Assert.Equal((winner, 1), (See(g).Scores[0].PlayerId, See(g).Scores[0].Points));
        Assert.Equal(0, See(g).Scores[1].Points);
    }

    [Fact]
    public void A_line_does_not_go_round_the_edge()
    {
        var board = new string('.', 100).ToCharArray();
        foreach (var i in new[] { 7, 8, 9, 10, 11 }) board[i] = 'X'; // three at the end of one row, two at the start of the next
        Assert.Empty(FiveGame.LineThrough(board, 10, 9));
        board[5] = board[6] = 'X';
        Assert.Equal([5, 6, 7, 8, 9], FiveGame.LineThrough(board, 10, 9).ToArray());
    }

    [Fact]
    public void They_move_in_turn_and_never_on_a_taken_square()
    {
        var g = Started();
        var (first, second) = (See(g).TurnId!, See(g).TurnId == "p0" ? "p1" : "p0");
        Assert.Throws<StandingRuleException>(() => g.Pick(second, g.Turn, 0, Now));
        g.Pick(first, g.Turn, 0, Now);
        Assert.Equal((second, 0), (See(g).TurnId!, See(g).Last!.Value));
        Assert.Throws<StandingRuleException>(() => g.Pick(second, g.Turn, 0, Now));
        g.Pick(first, g.Turn - 1, 1, Now); // a tap that came late
        Assert.Equal(second, See(g).TurnId);
    }

    [Fact]
    public void Out_of_time_loses_the_turn_only()
    {
        var g = Started();
        var first = See(g).TurnId;
        g.TimeUp(Now.AddSeconds(10));
        Assert.Equal(first, See(g).TurnId);
        g.TimeUp(Now.AddSeconds(31));
        Assert.NotEqual(first, See(g).TurnId);
        Assert.Equal(StandingStage.Playing, See(g).Stage);
    }

    [Fact]
    public void The_one_who_lost_starts_the_next_round()
    {
        var g = Started();
        var winner = Win(g);
        g.Next(Now);
        Assert.NotEqual(winner, See(g).TurnId);
        Assert.DoesNotContain('X', See(g).Board);
        Assert.Null(See(g).Last);
    }

    [Fact]
    public void Two_wins_out_of_three_end_the_game()
    {
        var g = Started();
        var winner = Win(g);
        g.Next(Now);
        g.TimeUp(Now.AddMinutes(1)); // the other loses the turn, so the same one wins again
        Win(g);
        Assert.Equal(See(g).Round, See(g).Rounds);
        g.Next(Now);
        Assert.Equal(StandingStage.Ended, See(g).Stage);
        Assert.Equal([winner], See(g).Winners.ToArray());
    }

    [Fact]
    public void A_full_board_is_a_draw()
    {
        var g = Started(1, 5);
        // Pairs of rows, so nobody gets five: X X O O X / O O X X O …
        var squares = Enumerable.Range(0, 25).ToList();
        var xs = squares.Where(i => (i % 5 / 2 + i / 5) % 2 == 0).ToList();
        var os = squares.Except(xs).ToList();
        while (See(g).Stage == StandingStage.Playing)
        {
            var mine = See(g).TurnId == "p0" ? xs : os;
            if (mine.Count == 0) { g.TimeUp(Now.AddHours(1)); continue; }
            g.Pick(See(g).TurnId!, g.Turn, mine[0], Now);
            mine.RemoveAt(0);
        }
        Assert.Empty(See(g).Line);
        Assert.All(See(g).Scores, s => Assert.Equal(0, s.Points));
        g.Next(Now);
        Assert.Empty(See(g).Winners);
    }

    [Fact]
    public void It_is_for_two_and_ends_when_one_leaves()
    {
        Assert.Throws<StandingRuleException>(() => new FiveGame(Enumerable.Range(0, 3).Select(i => new Player($"p{i}", "P", Lang.En)), new FiveSettings()));
        var g = Started();
        g.Leave("p1", Now);
        Assert.Equal(StandingStage.Ended, See(g).Stage);
    }

    [Fact]
    public void It_begins_when_every_person_has_read_the_rules()
    {
        var g = new FiveGame([new("p0", "P0", Lang.En), new("p1", "P1", Lang.En)], new FiveSettings());
        g.Read("p0", Now);
        g.Read("p0", Now);
        Assert.Equal(StandingStage.Ready, g.Stage);
        Assert.Equal(["p0"], See(g).ReadIds.ToArray());
        g.Read("p1", Now);
        Assert.Equal(StandingStage.Playing, g.Stage);

        var withBot = new FiveGame([new("p0", "P0", Lang.En), new("b", "Bot", Lang.En) { Bot = true }], new FiveSettings());
        withBot.Read("p0", Now);
        Assert.Equal(StandingStage.Playing, withBot.Stage); // a bot needs not read
    }
}
