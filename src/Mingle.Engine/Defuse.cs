using System.Collections.Immutable;

namespace Mingle.Engine;

public enum DefuseStage { Ready, Defusing, Ended }

/// <summary>
/// The puzzles on a bomb. What <see cref="DefusePuzzle.Shown"/> (the bomb's side) and <see cref="DefusePuzzle.Manual"/>
/// (the instructions' side) hold, and what a press is:
/// <list type="bullet">
/// <item>Wires: the wires' colours | the rules, in <see cref="DefusePuzzle.Rules"/> | the wire to cut.</item>
/// <item>Faces: four faces | three columns of <see cref="DefuseGame.Column"/> faces, one column has all four | the next face from the top of it.</item>
/// <item>Lights: the colours that blink, in order | for each colour, the one to press | the next colour.</item>
/// <item>Button: the colour that lights up while held | for each colour, the digit | the seconds on the clock at release.</item>
/// <item>AboutUs: both phones show a question | nothing | which of the two players; both must pick the same one.</item>
/// <item>Maze: the cell to reach | each cell's walls (1 up, 2 right, 4 down, 8 left) | a direction 0 to 3 in that order.</item>
/// <item>Switches: each switch's lamp, colour * 2 + 1 with a star | up (1) or down (0) for each such lamp | all switches as bits.</item>
/// <item>Number: the number | a, limit, b, c: halve an even one, add a to an odd one; then above the limit take b away, else add c | the result.</item>
/// <item>Difference: 16 shapes | the same 16 with one changed | the changed one.</item>
/// <item>Signal: long (1) and short (0) blinks | six signals, one for each picture | the picture.</item>
/// <item>Words: the word on the screen, then the words on the buttons | for each word on the screen, the one to press | the button.</item>
/// </list>
/// </summary>
public enum DefuseKind { Wires, Faces, Lights, Button, AboutUs, Maze, Switches, Number, Difference, Signal, Words }

public enum WireIf { Count, None, Last, Else }

/// <param name="Cut">The wire to cut, from 0; <see cref="LastWire"/>, or <see cref="LastOfColor"/> for the last one of <paramref name="Color"/>.</param>
public sealed record WireRule(WireIf If, int Color, int Count, int Cut)
{
    public const int LastWire = -1, LastOfColor = -2;

    public bool Holds(IReadOnlyList<int> wires) => If switch
    {
        WireIf.Count => wires.Count(w => w == Color) == Count,
        WireIf.None => !wires.Contains(Color),
        WireIf.Last => wires[^1] == Color,
        _ => true,
    };

    public int WireIn(IReadOnlyList<int> wires) => Cut switch
    {
        LastWire => wires.Count - 1,
        LastOfColor => wires.ToList().LastIndexOf(Color),
        _ => Cut,
    };
}

/// <param name="Bombs">How many bombs a game has; the two swap phones after each.</param>
/// <param name="Seconds">Time for the first bomb, which has <see cref="DefuseGame.FirstPuzzles"/> puzzles.</param>
/// <param name="MoreSeconds">On top of that for every further puzzle on a bomb.</param>
/// <param name="Mistakes">The mistake that blows the bomb up.</param>
public sealed record DefuseSettings(int Bombs = 3, int Seconds = 180, int MoreSeconds = 40, int Mistakes = 3);

/// <summary>One puzzle as one player sees it; the other side's half is empty.</summary>
/// <param name="Done">How many presses of a longer answer are in.</param>
/// <param name="Place">Maze: the cell we are in, for the bomb's side.</param>
/// <param name="Question">AboutUs: the question.</param>
/// <param name="PickedIds">AboutUs: who has picked.</param>
public sealed record DefusePuzzle(DefuseKind Kind, bool Solved, ImmutableArray<int> Shown, ImmutableArray<int> Manual,
    ImmutableArray<WireRule> Rules, int Done, int Place, string? Question, ImmutableArray<string> PickedIds);

public sealed record DefusedBomb(bool Defused, int SecondsLeft, int Mistakes);

/// <param name="Bomb">The bomb being defused, or the one about to start, from 1.</param>
/// <param name="HolderId">Who has the bomb; the other one has the instructions.</param>
/// <param name="SecondsLeft">On the bomb's clock when this view was made.</param>
/// <param name="Speed">How fast that clock runs: 1, and faster after every mistake.</param>
public sealed record DefuseView(
    DefuseStage Stage,
    int Bomb,
    int Bombs,
    string HolderId,
    int Mistakes,
    int MaxMistakes,
    double SecondsLeft,
    double Speed,
    ImmutableArray<string> PlayerIds,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<DefusePuzzle> Puzzles,
    ImmutableArray<DefusedBomb> Played);

public sealed class DefuseRuleException(string message) : Exception(message);

/// <summary>
/// «Կտրիր լարը» (Defuse), for two: one phone is a bomb with puzzles on it, the other has the instructions, and the two
/// talk each other through it before the clock runs out. A mistake speeds the clock up, the last allowed one blows the
/// bomb up. The puzzles and their instructions are made up every time. The two swap phones after every bomb, and win or
/// lose together. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class DefuseGame : IPlaysCards
{
    public const int Players = 2;
    public const int FirstPuzzles = 3, MostPuzzles = 5;
    public const int WireColors = 5, LampColors = 4;
    /// <summary>A face is hair * 9 + eyes * 3 + mouth, three of each.</summary>
    public const int Faces = 27, Column = 5;
    public const int MazeSize = 5;
    public const int Shapes = 8, Signals = 6, SignalLength = 4, Words = 8;
    public const double FasterPerMistake = 0.25;
    /// <summary>A second tap right after a mistake is the same slip, not another mistake.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(700);

    private sealed class Puzzle(DefuseKind kind, ImmutableArray<int> shown, ImmutableArray<int> manual, params int[] answer)
    {
        public DefuseKind Kind { get; } = kind;
        public ImmutableArray<int> Shown { get; } = shown;
        public ImmutableArray<int> Manual { get; } = manual;
        public ImmutableArray<WireRule> Rules { get; init; } = [];
        public int[] Answer { get; } = answer;
        public int Done { get; set; }
        public int Place { get; set; }
        public bool Solved { get; set; }
        public Card? Card { get; set; }
        public Dictionary<string, int> Picks { get; } = [];
    }

    private readonly ImmutableArray<Player> players;
    private readonly DefuseSettings settings;
    private readonly Random random;
    private readonly Queue<Card> questions;
    private readonly List<string> asked = [];
    private readonly List<DefuseKind> bag = [];
    private readonly HashSet<string> ready = [];
    private readonly List<DefusedBomb> played = [];
    private readonly int first;
    private List<Puzzle> puzzles = [];
    private int mistakes;
    private double left;
    private DateTimeOffset since, lastMistake;

    public DefuseStage Stage { get; private set; } = DefuseStage.Ready;
    public int Bomb { get; private set; } = 1;

    /// <param name="cards">Me-or-you cards for the questions about the two; without any, that puzzle stays out.</param>
    public DefuseGame(IEnumerable<Player> players, IEnumerable<Card> cards, DefuseSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length != Players) throw new DefuseRuleException("This game is for two players.");
        if (settings.Bombs is < 1 or > 10) throw new DefuseRuleException("1 to 10 bombs.");
        this.settings = settings;
        random = new Random(seed);
        first = random.Next(Players);
        // The light ones: there is no time to think about a deep question here.
        questions = new(cards.Where(c => c.KindId == CardKinds.MeOrYou.Id && c.Depth == 1).DistinctBy(c => c.Id).Freshest(fresh, random));
    }

    public IEnumerable<string> PlayedCardIds => asked;

    private string HolderId => players[(first + Bomb - 1) % Players].Id;
    private double Speed => 1 + mistakes * FasterPerMistake;

    private double LeftAt(DateTimeOffset now) => Math.Max(0, left - (now - since).TotalSeconds * Speed);

    /// <summary>I know which side I am on; once both are ready the clock starts.</summary>
    public void Ready(string playerId, DateTimeOffset now)
    {
        RequirePlayer(playerId);
        if (Stage != DefuseStage.Ready) return;
        ready.Add(playerId);
        if (ready.Count < Players) return;
        ready.Clear();
        var count = Math.Min(MostPuzzles, FirstPuzzles + Bomb - 1);
        puzzles = [.. NextKinds(count).Select(Make)];
        mistakes = 0;
        left = settings.Seconds + (count - FirstPuzzles) * settings.MoreSeconds;
        (since, lastMistake) = (now, default);
        Stage = DefuseStage.Defusing;
    }

    /// <summary>One press on a puzzle; see <see cref="DefuseKind"/> for what <paramref name="value"/> is.</summary>
    public void Press(string playerId, int puzzle, int value, DateTimeOffset now)
    {
        RequirePlayer(playerId);
        // A tap that crossed the end of the bomb, or a second tap on the way: nothing to do.
        if (Stage != DefuseStage.Defusing || puzzle < 0 || puzzle >= puzzles.Count || puzzles[puzzle].Solved) return;
        if (LeftAt(now) <= 0) { Finish(false, now); return; }
        if (now - lastMistake < Grace) return;
        var p = puzzles[puzzle];
        if (p.Kind != DefuseKind.AboutUs && playerId != HolderId) throw new DefuseRuleException("The bomb is on the other phone.");

        bool right;
        switch (p.Kind)
        {
            case DefuseKind.AboutUs:
                if (value is < 0 or >= Players) throw new DefuseRuleException("Pick one of you.");
                p.Picks[playerId] = value;
                if (p.Picks.Count < Players) return;
                right = p.Solved = p.Picks.Values.Distinct().Count() == 1;
                if (!right) Ask(p);
                break;
            case DefuseKind.Maze:
                if (value is < 0 or > 3) throw new DefuseRuleException("Go up, right, down or left.");
                right = (p.Manual[p.Place] & 1 << value) == 0;
                if (right) p.Place += Step(value);
                p.Solved = p.Place == p.Shown[0];
                break;
            case DefuseKind.Button:
                // The phone says what its clock showed; ours only checks that it is about right.
                right = p.Solved = value % 10 == p.Answer[0] && Math.Abs(value - LeftAt(now)) < 4;
                break;
            default:
                right = value == p.Answer[p.Done];
                if (right) p.Done++;
                p.Solved = p.Done == p.Answer.Length;
                break;
        }

        if (!right)
        {
            left = LeftAt(now);
            (since, lastMistake) = (now, now);
            mistakes++;
        }
        if (mistakes >= settings.Mistakes) Finish(false, now);
        else if (puzzles.All(x => x.Solved)) Finish(true, now);
    }

    /// <summary>A phone's clock is at zero. Too early by ours does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == DefuseStage.Defusing && LeftAt(now) <= 0) Finish(false, now);
    }

    public void End() => Stage = DefuseStage.Ended;

    private void Finish(bool defused, DateTimeOffset now)
    {
        played.Add(new(defused, (int)Math.Ceiling(LeftAt(now)), mistakes));
        puzzles = [];
        if (Bomb >= settings.Bombs) { Stage = DefuseStage.Ended; return; }
        Bomb++;
        Stage = DefuseStage.Ready;
    }

    /// <summary>Different puzzles on one bomb, and every kind once before any comes again.</summary>
    private List<DefuseKind> NextKinds(int count)
    {
        List<DefuseKind> kinds = [];
        while (kinds.Count < count)
        {
            if (bag.All(kinds.Contains))
                bag.AddRange(Enum.GetValues<DefuseKind>().Where(k => k != DefuseKind.AboutUs || questions.Count > 0).OrderBy(_ => random.Next()));
            var kind = bag.First(k => !kinds.Contains(k));
            bag.Remove(kind);
            kinds.Add(kind);
        }
        return kinds;
    }

    private Puzzle Make(DefuseKind kind) => kind switch
    {
        DefuseKind.Wires => Wires(),
        DefuseKind.Faces => FaceColumns(),
        DefuseKind.Lights => Lights(),
        DefuseKind.Button => Button(),
        DefuseKind.AboutUs => AboutUs(),
        DefuseKind.Maze => Maze(),
        DefuseKind.Switches => Switches(),
        DefuseKind.Number => Number(),
        DefuseKind.Difference => Difference(),
        DefuseKind.Signal => Signal(),
        _ => WordButtons(),
    };

    private int[] Some(int count, int of) => [.. Enumerable.Range(0, count).Select(_ => random.Next(of))];
    private int[] Shuffled(int count) => [.. Enumerable.Range(0, count).OrderBy(_ => random.Next())];

    private Puzzle Wires()
    {
        const int rules = 4;
        var wires = Some(Math.Min(6, 3 + Bomb), WireColors);
        // Any of the lines may be the one that counts, so reading only the first or the last does not pay.
        var target = random.Next(rules + 1);
        while (true)
        {
            List<WireRule> list = [];
            while (list.Count < rules)
            {
                var (condition, color) = ((WireIf)random.Next(3), random.Next(WireColors));
                if (list.Any(r => r.If == condition && r.Color == color)) continue;
                var cut = random.Next(5) is var c && c < 4 ? c : WireRule.LastWire;
                list.Add(condition == WireIf.Count
                    ? new(condition, color, random.Next(1, 4), random.Next(2) == 0 ? WireRule.LastOfColor : cut)
                    : new(condition, color, 0, cut));
            }
            list.Add(new(WireIf.Else, 0, 0, random.Next(4)));
            if (list.FindIndex(r => r.Holds(wires)) == target) return new(DefuseKind.Wires, [.. wires], [], list[target].WireIn(wires)) { Rules = [.. list] };
        }
    }

    private Puzzle FaceColumns()
    {
        // The other two columns each share faces with the right one, but no column but that has all four.
        var all = Shuffled(Faces);
        var right = all[..Column];
        var shown = right.OrderBy(_ => random.Next()).Take(4).ToArray();
        int[] Other(int skip) => [.. shown.OrderBy(_ => random.Next()).Take(2).Concat(all.Skip(skip).Take(Column - 2)).OrderBy(_ => random.Next())];
        int[][] columns = [right, Other(Column), Other(Column * 2)];
        return new(DefuseKind.Faces, [.. shown], [.. columns.OrderBy(_ => random.Next()).SelectMany(c => c)],
            [.. right.Where(shown.Contains).Select(f => Array.IndexOf(shown, f))]);
    }

    private Puzzle Lights()
    {
        var blinks = Some(Math.Min(5, 2 + Bomb), LampColors);
        var press = Shuffled(LampColors);
        return new(DefuseKind.Lights, [.. blinks], [.. press], [.. blinks.Select(b => press[b])]);
    }

    private Puzzle Button()
    {
        var digits = Shuffled(10)[..LampColors];
        var light = random.Next(LampColors);
        return new(DefuseKind.Button, [light], [.. digits], digits[light]);
    }

    private Puzzle AboutUs()
    {
        var puzzle = new Puzzle(DefuseKind.AboutUs, [], []);
        Ask(puzzle);
        return puzzle;
    }

    /// <summary>A new question about the two; after the last one they start over.</summary>
    private void Ask(Puzzle puzzle)
    {
        puzzle.Picks.Clear();
        puzzle.Card = questions.Dequeue();
        questions.Enqueue(puzzle.Card);
        asked.Add(puzzle.Card.Id);
    }

    private static int Step(int direction) => direction switch { 0 => -MazeSize, 1 => 1, 2 => MazeSize, _ => -1 };

    private Puzzle Maze()
    {
        var walls = Enumerable.Repeat(15, MazeSize * MazeSize).ToArray();
        // Walk at random into cells not seen yet, knocking the wall down; back up when stuck. One way between any two cells.
        Stack<int> path = new([random.Next(walls.Length)]);
        HashSet<int> seen = [path.Peek()];
        while (path.TryPeek(out var cell))
        {
            var ways = Enumerable.Range(0, 4).Where(d => Inside(cell, d) && !seen.Contains(cell + Step(d))).ToList();
            if (ways.Count == 0) { path.Pop(); continue; }
            var way = ways[random.Next(ways.Count)];
            var next = cell + Step(way);
            walls[cell] &= ~(1 << way);
            walls[next] &= ~(1 << (way + 2) % 4);
            seen.Add(next);
            path.Push(next);
        }
        var start = random.Next(walls.Length);
        var away = Distances(walls, start);
        // A trip of 5 to 8 steps: long enough to need directions, short enough for the clock.
        var goals = Enumerable.Range(0, walls.Length).Where(c => away[c] is >= 5 and <= 8).ToList();
        return goals.Count == 0 ? Maze() : new(DefuseKind.Maze, [goals[random.Next(goals.Count)]], [.. walls]) { Place = start };
    }

    private static bool Inside(int cell, int direction) => direction switch
    {
        0 => cell >= MazeSize,
        1 => cell % MazeSize < MazeSize - 1,
        2 => cell < MazeSize * (MazeSize - 1),
        _ => cell % MazeSize > 0,
    };

    private static int[] Distances(int[] walls, int start)
    {
        var away = Enumerable.Repeat(-1, walls.Length).ToArray();
        away[start] = 0;
        Queue<int> queue = new([start]);
        while (queue.TryDequeue(out var cell))
            foreach (var d in Enumerable.Range(0, 4).Where(d => (walls[cell] & 1 << d) == 0 && away[cell + Step(d)] < 0))
            {
                away[cell + Step(d)] = away[cell] + 1;
                queue.Enqueue(cell + Step(d));
            }
        return away;
    }

    private Puzzle Switches()
    {
        int[] up = [.. Shuffled(LampColors * 2).Select(n => n % 2)];
        int[] lamps;
        // All down is how they start, so that is never the answer.
        do lamps = Some(5, up.Length); while (lamps.All(l => up[l] == 0));
        return new(DefuseKind.Switches, [.. lamps], [.. up], lamps.Select((l, i) => up[l] << i).Sum());
    }

    private Puzzle Number()
    {
        var number = random.Next(20, 80);
        var (a, limit, b, c) = (random.Next(3, 10), random.Next(25, 46), random.Next(3, 10), random.Next(3, 10));
        var half = number % 2 == 0 ? number / 2 : number + a;
        return new(DefuseKind.Number, [number], [a, limit, b, c], half > limit ? half - b : half + c);
    }

    private Puzzle Difference()
    {
        var shapes = Some(16, Shapes);
        var other = random.Next(shapes.Length);
        var changed = shapes.ToArray();
        changed[other] = (shapes[other] + random.Next(1, Shapes)) % Shapes;
        return new(DefuseKind.Difference, [.. shapes], [.. changed], other);
    }

    private Puzzle Signal()
    {
        static IEnumerable<int> Blinks(int signal) => Enumerable.Range(0, SignalLength).Select(i => signal >> i & 1);
        var signals = Shuffled(1 << SignalLength)[..Signals];
        var picture = random.Next(Signals);
        return new(DefuseKind.Signal, [.. Blinks(signals[picture])], [.. signals.SelectMany(Blinks)], picture);
    }

    private Puzzle WordButtons()
    {
        int[] press;
        do press = Shuffled(Words); while (press.Where((w, i) => w == i).Any());
        var screen = random.Next(Words);
        int[] buttons = [.. Shuffled(Words).Where(w => w != press[screen]).Take(5).Append(press[screen]).OrderBy(_ => random.Next())];
        return new(DefuseKind.Words, [screen, .. buttons], [.. press], Array.IndexOf(buttons, press[screen]));
    }

    public DefuseView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var holder = playerId == HolderId;
        return new(
            Stage,
            Bomb,
            settings.Bombs,
            HolderId,
            mistakes,
            settings.Mistakes,
            Stage == DefuseStage.Defusing ? LeftAt(now) : 0,
            Speed,
            [.. players.Select(p => p.Id)],
            [.. ready],
            [.. puzzles.Select(p => new DefusePuzzle(p.Kind, p.Solved, holder ? p.Shown : [], holder ? [] : p.Manual, holder ? [] : p.Rules,
                p.Done, holder ? p.Place : 0, p.Card?.TextFor(lang).Text, [.. p.Picks.Keys]))],
            [.. played]);
    }

    private void RequirePlayer(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new DefuseRuleException("Not a player in this game.");
    }
}
