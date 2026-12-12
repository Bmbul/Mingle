using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class DefuseTests
{
    private static readonly Player[] Two = [new("a", "Ani", Lang.En), new("b", "Arman", Lang.En)];
    private static readonly DateTimeOffset Start = new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);

    private static DefuseGame Game(int seed, DefuseSettings? settings = null) => new(Two, settings ?? new(), seed);

    private static (string Holder, string Reader) Sides(DefuseGame g)
    {
        var holder = g.ForPlayer("a", Start).HolderId;
        return (holder, holder == "a" ? "b" : "a");
    }

    private static void BeginBomb(DefuseGame g, DateTimeOffset now) { g.Ready("a", now); g.Ready("b", now); }

    /// <summary>Solves a puzzle the way two people do: from what the bomb shows and what the instructions say, and nothing else.</summary>
    private static DateTimeOffset Solve(DefuseGame g, int index, DateTimeOffset now)
    {
        var (holder, reader) = Sides(g);
        DefusePuzzle Bomb() => g.ForPlayer(holder, now).Puzzles[index];
        var bomb = Bomb();
        var (shown, manual) = (bomb.Shown, g.ForPlayer(reader, now).Puzzles[index].Manual);
        void Press(int value) => g.Press(holder, index, value, now);
        switch (bomb.Kind)
        {
            case DefuseKind.Wires:
                var rule = g.ForPlayer(reader, now).Puzzles[index].Rules.First(r => r.Holds(shown));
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
                var clock = (int)Math.Ceiling(g.ForPlayer(holder, now).SecondsLeft);
                var wait = (clock - manual[shown[0]] + 100) % 10;
                now = now.AddSeconds(wait / g.ForPlayer(holder, now).Speed);
                Press(clock - wait);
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
            case DefuseKind.Memory:
                List<(int Place, int Number)> pressed = [];
                for (var round = 0; round < DefuseGame.MemoryRounds; round++)
                {
                    var now4 = Bomb().Shown;
                    var buttons = now4[1..];
                    var told = manual[round * DefuseGame.MemoryButtons + now4[0]];
                    var place = (MemoryRule)(told / 4) switch
                    {
                        MemoryRule.Place => told % 4,
                        MemoryRule.Number => buttons.IndexOf(told % 4),
                        MemoryRule.SamePlace => pressed[told % 4].Place,
                        _ => buttons.IndexOf(pressed[told % 4].Number),
                    };
                    pressed.Add((place, buttons[place]));
                    Press(place);
                }
                break;
            case DefuseKind.Lock:
                var columns = shown.Chunk(DefuseGame.LockColumns).ToArray();
                var code = Assert.Single(manual.Chunk(DefuseGame.LockColumns), c => c.Select((picture, i) => columns[i].Contains(picture)).All(x => x));
                Press(code.Select((picture, i) => Array.IndexOf(columns[i], picture) << 2 * i).Sum());
                break;
            case DefuseKind.Scales:
                var goal = shown.Take(DefuseGame.FruitsLeft).Sum(f => manual[f]);
                var choices = shown[DefuseGame.FruitsLeft..];
                Press(Enumerable.Range(1, 31).First(bits => choices.Where((_, i) => (bits & 1 << i) != 0).Sum(f => manual[f]) == goal));
                break;
            case DefuseKind.Suspect:
                Assert.Equal(3, manual.Chunk(4).Select(l => l[0]).Distinct().Count()); // three different questions
                var looks = manual.Chunk(4).Select(l => shown.Count(f => DefuseGame.HasFeature(f, l[0])) >= l[1] ? l[2] : l[3]).ToArray();
                Press(shown.IndexOf(Assert.Single(shown, f => looks.All(l => DefuseGame.HasFeature(f, l)))));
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
                var puzzles = g.ForPlayer("a", now).Puzzles;
                Assert.Equal(2 + bomb, puzzles.Select(p => p.Kind).Distinct().Count());
                Assert.Equal(Math.Min(bomb, 2), puzzles.Count(p => DefuseGame.IsHard(p.Kind)));
                seen.UnionWith(puzzles.Select(p => p.Kind));
                for (var i = 0; i < puzzles.Length; i++) now = Solve(g, i, now);
                var last = g.ForPlayer("a", now).Played[^1];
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
        foreach (var p in g.ForPlayer(holder, Start).Puzzles) { Assert.Empty(p.Manual); Assert.Empty(p.Rules); }
        foreach (var p in g.ForPlayer(reader, Start).Puzzles) { Assert.Empty(p.Shown); Assert.Equal(0, p.Place); }

        g.TimeUp(Start.AddSeconds(211));
        Assert.Equal(DefuseStage.Ready, g.Stage);
        Assert.False(Assert.Single(g.ForPlayer(holder, Start).Played).Defused);
        Assert.Equal(reader, Sides(g).Holder);
    }

    /// <summary>A game whose first bomb has <paramref name="kind"/> on it, begun; and where.</summary>
    private static (DefuseGame Game, int Index) With(DefuseKind kind, DefuseSettings? settings = null)
    {
        for (var seed = 0; ; seed++)
        {
            var g = Game(seed, settings);
            BeginBomb(g, Start);
            var puzzles = g.ForPlayer("a", Start).Puzzles;
            if (puzzles.FirstOrDefault(p => p.Kind == kind) is { } found) return (g, puzzles.IndexOf(found));
        }
    }

    [Fact]
    public void Mistakes_speed_the_clock_up_and_the_third_blows_the_bomb_up()
    {
        var (g, i) = With(DefuseKind.Number);
        var (holder, _) = Sides(g);
        DefuseView At(DateTimeOffset now) => g.ForPlayer(holder, now);

        g.Press(holder, i, 999, Start.AddSeconds(10));
        g.Press(holder, i, 999, Start.AddSeconds(10.1)); // the same slip
        Assert.Equal(1, At(Start.AddSeconds(10)).Mistakes);
        Assert.Equal(200, At(Start.AddSeconds(10)).SecondsLeft, 3);
        Assert.Equal(187.5, At(Start.AddSeconds(20)).SecondsLeft, 3); // a quarter faster

        g.Press(holder, i, 999, Start.AddSeconds(20));
        Assert.Equal(DefuseStage.Defusing, g.Stage);
        g.Press(holder, i, 999, Start.AddSeconds(22));
        Assert.Equal(DefuseStage.Ready, g.Stage);
        Assert.Equal(new DefusedBomb(false, 185, 3), At(Start).Played[^1]);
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
        Assert.Equal(0, g.ForPlayer(holder, Start).Mistakes);
    }

    [Fact]
    public void Letting_the_button_go_at_a_time_the_clock_did_not_show_is_a_mistake()
    {
        var (g, i) = With(DefuseKind.Button);
        var (holder, reader) = Sides(g);
        var digit = g.ForPlayer(reader, Start).Puzzles[i].Manual[g.ForPlayer(holder, Start).Puzzles[i].Shown[0]];
        g.Press(holder, i, 50 + digit, Start); // the clock shows 210
        Assert.Equal(1, g.ForPlayer(holder, Start).Mistakes);
    }

    [Fact]
    public void Scales_need_the_same_weight_on_both_sides()
    {
        var (g, i) = With(DefuseKind.Scales);
        var (holder, _) = Sides(g);
        g.Press(holder, i, 0, Start); // nothing on the right
        Assert.Equal(1, g.ForPlayer(holder, Start).Mistakes);
        Solve(g, i, Start.AddSeconds(5));
        Assert.True(g.ForPlayer(holder, Start).Puzzles[i].Solved);
    }

    [Fact]
    public void Needs_two_players() => Assert.Throws<DefuseRuleException>(() => new DefuseGame([Two[0]], new(), 1));
}
