using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class DefuseTests
{
    private static readonly Player[] Two = [new("a", "Ani", Lang.En), new("b", "Arman", Lang.En)];
    private static readonly DateTimeOffset Start = new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);

    private static readonly Card[] Cards = [.. Enumerable.Range(1, 10).Select(i =>
        new Card($"c{i}", "meyou", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Who {i}?"))))];

    private static DefuseGame Game(int seed, DefuseSettings? settings = null, Card[]? cards = null) => new(Two, cards ?? Cards, settings ?? new(), seed);

    private static (string Holder, string Reader) Sides(DefuseGame g)
    {
        var holder = g.ForPlayer("a", Lang.En, Start).HolderId;
        return (holder, holder == "a" ? "b" : "a");
    }

    private static void BeginBomb(DefuseGame g, DateTimeOffset now) { g.Ready("a", now); g.Ready("b", now); }

    /// <summary>Solves a puzzle the way two people do: from what the bomb shows and what the instructions say, and nothing else.</summary>
    private static DateTimeOffset Solve(DefuseGame g, int index, DateTimeOffset now)
    {
        var (holder, reader) = Sides(g);
        DefusePuzzle Bomb() => g.ForPlayer(holder, Lang.En, now).Puzzles[index];
        var bomb = Bomb();
        var (shown, manual) = (bomb.Shown, g.ForPlayer(reader, Lang.En, now).Puzzles[index].Manual);
        void Press(int value) => g.Press(holder, index, value, now);
        switch (bomb.Kind)
        {
            case DefuseKind.Wires:
                var rule = g.ForPlayer(reader, Lang.En, now).Puzzles[index].Rules.First(r => r.Holds(shown));
                Press(rule.WireIn(shown));
                break;
            case DefuseKind.Faces:
                var column = Assert.Single(manual.Chunk(DefuseGame.Column), c => shown.All(c.Contains));
                foreach (var face in column.Where(shown.Contains)) Press(shown.IndexOf(face));
                break;
            case DefuseKind.Lights:
                foreach (var light in shown) Press(manual[light]);
                break;
            case DefuseKind.Button:
                var clock = (int)Math.Ceiling(g.ForPlayer(holder, Lang.En, now).SecondsLeft);
                var wait = (clock - manual[shown[0]] + 100) % 10;
                now = now.AddSeconds(wait / g.ForPlayer(holder, Lang.En, now).Speed);
                Press(clock - wait);
                break;
            case DefuseKind.AboutUs:
                Press(1);
                g.Press(reader, index, 1, now);
                break;
            case DefuseKind.Maze:
                foreach (var way in Way(manual, bomb.Place, shown[0])) Press(way);
                break;
            case DefuseKind.Switches:
                Press(shown.Select((lamp, i) => manual[lamp] << i).Sum());
                break;
            case DefuseKind.Number:
                var first = shown[0] % 2 == 0 ? shown[0] / 2 : shown[0] + manual[0];
                Press(first > manual[1] ? first - manual[2] : first + manual[3]);
                break;
            case DefuseKind.Difference:
                Press(Assert.Single(Enumerable.Range(0, 16), i => shown[i] != manual[i]));
                break;
            case DefuseKind.Signal:
                Press(Assert.Single(Enumerable.Range(0, DefuseGame.Signals), i => manual.Skip(i * DefuseGame.SignalLength).Take(DefuseGame.SignalLength).SequenceEqual(shown)));
                break;
            case DefuseKind.Words:
                Press(shown.IndexOf(manual[shown[0]], 1) - 1);
                break;
        }
        return now;
    }

    private static List<int> Way(ImmutableArray<int> walls, int from, int to, int came = -1)
    {
        if (from == to) return [];
        foreach (var d in Enumerable.Range(0, 4).Where(d => d != came && (walls[from] & 1 << d) == 0))
        {
            var next = from + (d switch { 0 => -DefuseGame.MazeSize, 1 => 1, 2 => DefuseGame.MazeSize, _ => -1 });
            if (Way(walls, next, to, (d + 2) % 4) is var rest && (next == to || rest.Count > 0)) return [d, .. rest];
        }
        return [];
    }

    [Fact]
    public void Every_puzzle_can_be_solved_from_the_bomb_and_the_instructions_alone()
    {
        HashSet<DefuseKind> seen = [];
        for (var seed = 0; seed < 150; seed++)
        {
            var g = Game(seed);
            var now = Start;
            for (var bomb = 1; bomb <= 3; bomb++)
            {
                BeginBomb(g, now);
                var puzzles = g.ForPlayer("a", Lang.En, now).Puzzles;
                Assert.Equal(2 + bomb, puzzles.Select(p => p.Kind).Distinct().Count());
                seen.UnionWith(puzzles.Select(p => p.Kind));
                for (var i = 0; i < puzzles.Length; i++) now = Solve(g, i, now);
                var last = g.ForPlayer("a", Lang.En, now).Played[^1];
                Assert.True(last.Defused, $"seed {seed}, bomb {bomb}: {string.Join(", ", puzzles.Select(p => p.Kind))}");
                Assert.Equal(0, last.Mistakes);
            }
            Assert.Equal(DefuseStage.Ended, g.Stage);
        }
        Assert.Equal(Enum.GetValues<DefuseKind>().Length, seen.Count);
    }

    [Fact]
    public void Each_phone_gets_only_its_own_side_and_the_two_swap_after_a_bomb()
    {
        var g = Game(1);
        BeginBomb(g, Start);
        var (holder, reader) = Sides(g);
        foreach (var p in g.ForPlayer(holder, Lang.En, Start).Puzzles) { Assert.Empty(p.Manual); Assert.Empty(p.Rules); }
        foreach (var p in g.ForPlayer(reader, Lang.En, Start).Puzzles) { Assert.Empty(p.Shown); Assert.Equal(0, p.Place); }

        g.TimeUp(Start.AddSeconds(181));
        Assert.Equal(DefuseStage.Ready, g.Stage);
        Assert.False(Assert.Single(g.ForPlayer(holder, Lang.En, Start).Played).Defused);
        Assert.Equal(reader, Sides(g).Holder);
    }

    /// <summary>A game whose first bomb has <paramref name="kind"/> on it, begun; and where.</summary>
    private static (DefuseGame Game, int Index) With(DefuseKind kind, DefuseSettings? settings = null)
    {
        for (var seed = 0; ; seed++)
        {
            var g = Game(seed, settings);
            BeginBomb(g, Start);
            var puzzles = g.ForPlayer("a", Lang.En, Start).Puzzles;
            if (puzzles.FirstOrDefault(p => p.Kind == kind) is { } found) return (g, puzzles.IndexOf(found));
        }
    }

    [Fact]
    public void Mistakes_speed_the_clock_up_and_the_third_blows_the_bomb_up()
    {
        var (g, i) = With(DefuseKind.Number);
        var (holder, _) = Sides(g);
        DefuseView At(DateTimeOffset now) => g.ForPlayer(holder, Lang.En, now);

        g.Press(holder, i, 999, Start.AddSeconds(10));
        g.Press(holder, i, 999, Start.AddSeconds(10.1)); // the same slip
        Assert.Equal(1, At(Start.AddSeconds(10)).Mistakes);
        Assert.Equal(170, At(Start.AddSeconds(10)).SecondsLeft, 3);
        Assert.Equal(157.5, At(Start.AddSeconds(20)).SecondsLeft, 3); // a quarter faster

        g.Press(holder, i, 999, Start.AddSeconds(20));
        Assert.Equal(DefuseStage.Defusing, g.Stage);
        g.Press(holder, i, 999, Start.AddSeconds(22));
        Assert.Equal(DefuseStage.Ready, g.Stage);
        Assert.Equal(new DefusedBomb(false, 155, 3), At(Start).Played[^1]);
    }

    [Fact]
    public void Only_the_bombs_phone_presses_and_early_or_late_calls_change_nothing()
    {
        var (g, i) = With(DefuseKind.Wires);
        var (holder, reader) = Sides(g);
        Assert.Throws<DefuseRuleException>(() => g.Press(reader, i, 0, Start));
        Assert.Throws<DefuseRuleException>(() => g.Press("x", i, 0, Start));
        g.TimeUp(Start.AddSeconds(100));
        Assert.Equal(DefuseStage.Defusing, g.Stage);
        g.Press(holder, 99, 0, Start);
        Solve(g, i, Start);
        g.Press(holder, i, 99, Start.AddSeconds(5)); // solved already
        Assert.Equal(0, g.ForPlayer(holder, Lang.En, Start).Mistakes);
    }

    [Fact]
    public void Disagreeing_about_the_two_is_a_mistake_and_brings_another_question()
    {
        var (g, i) = With(DefuseKind.AboutUs);
        var before = g.ForPlayer("a", Lang.En, Start).Puzzles[i].Question;
        g.Press("a", i, 0, Start);
        Assert.Equal("a", Assert.Single(g.ForPlayer("b", Lang.En, Start).Puzzles[i].PickedIds));
        g.Press("b", i, 1, Start);
        var after = g.ForPlayer("b", Lang.En, Start);
        Assert.Equal(1, after.Mistakes);
        Assert.NotEqual(before, after.Puzzles[i].Question);
        Assert.Empty(after.Puzzles[i].PickedIds);
        Assert.Equal(2, g.PlayedCardIds.Count());
    }

    [Fact]
    public void Letting_the_button_go_at_a_time_the_clock_did_not_show_is_a_mistake()
    {
        var (g, i) = With(DefuseKind.Button);
        var (holder, reader) = Sides(g);
        var digit = g.ForPlayer(reader, Lang.En, Start).Puzzles[i].Manual[g.ForPlayer(holder, Lang.En, Start).Puzzles[i].Shown[0]];
        g.Press(holder, i, 50 + digit, Start); // the clock shows 180
        Assert.Equal(1, g.ForPlayer(holder, Lang.En, Start).Mistakes);
    }

    [Fact]
    public void Needs_two_players_and_leaves_the_question_out_without_cards()
    {
        Assert.Throws<DefuseRuleException>(() => new DefuseGame([Two[0]], Cards, new(), 1));
        for (var seed = 0; seed < 30; seed++)
        {
            var g = Game(seed, cards: []);
            BeginBomb(g, Start);
            Assert.DoesNotContain(g.ForPlayer("a", Lang.En, Start).Puzzles, p => p.Kind == DefuseKind.AboutUs);
        }
    }
}
