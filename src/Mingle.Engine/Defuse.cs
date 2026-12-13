using System.Collections.Immutable;

namespace Mingle.Engine;

public enum DefuseStage { Ready, Defusing, Ended, Teams }

/// <summary>What a player has of a puzzle: the bomb's half, the instructions, or neither.</summary>
public enum DefuseSide { None, Bomb, Manual }

/// <summary>
/// The puzzles on a bomb. What <see cref="DefusePuzzle.Shown"/> (the bomb's side) and <see cref="DefusePuzzle.Manual"/>
/// (the instructions' side) hold, and what a press is:
/// <list type="bullet">
/// <item>Wires: the wires' colours | the rules, in <see cref="DefusePuzzle.Rules"/> | the wire to cut.</item>
/// <item>Faces: four faces | three columns of <see cref="DefuseGame.Column"/> faces, one column has all four | the next face from the top of it.</item>
/// <item>Lights: the colours that blink, in order | for each colour, the one to press | the next colour.</item>
/// <item>Button: the colour that lights up while held | for each colour, the digit | the seconds on the clock at release.</item>
/// <item>Maze: the cell to reach | each cell's walls (1 up, 2 right, 4 down, 8 left) | a direction 0 to 3 in that order.</item>
/// <item>Switches: each switch's lamp, colour * 2 + 1 with a star | up (1) or down (0) for each such lamp | all switches as bits.</item>
/// <item>Number: the number | a, limit, b, c: halve an even one, add a to an odd one; then above the limit take b away, else add c | the result.</item>
/// <item>Difference: 16 shapes | the same 16 with one changed | the changed one.</item>
/// <item>Signal: long (1) and short (0) blinks | six signals, one for each picture | the picture.</item>
/// <item>Words: the word on the screen, then the words on the buttons | for each word on the screen, the one to press | the button.</item>
/// <item>Memory: this round's number on the screen, then the four on the buttons | for each round and number on the screen, a <see cref="MemoryRule"/> * 4 + its number | the button's place.</item>
/// <item>Lock: four columns of four pictures | codes of four pictures, one of them can be put together | the place in each column, as base 4 digits.</item>
/// <item>Scales: the fruits on the left, then the ones to choose from | what each fruit weighs | the chosen ones as bits; any that weigh the same will do.</item>
/// <item>Suspect: nine faces | three times: a feature to count, a limit, a feature of the suspect from that limit up, and one below it | the face.</item>
/// </list>
/// The last four are the hard ones, see <see cref="DefuseGame.IsHard"/>.
/// </summary>
public enum DefuseKind { Wires, Faces, Lights, Button, Maze, Switches, Number, Difference, Signal, Words, Memory, Lock, Scales, Suspect }

/// <summary>Memory: press the button at a place, the one with a number, or the place or number pressed in an earlier round.</summary>
public enum MemoryRule { Place, Number, SamePlace, SameNumber }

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

/// <param name="Bombs">How many bombs a game has; two players swap phones after each.</param>
/// <param name="Seconds">Time for the first bomb, which has <see cref="DefuseGame.FirstPuzzles"/> puzzles.</param>
/// <param name="MoreSeconds">On top of that for every further puzzle on a bomb; a hard one adds <see cref="DefuseGame.HardSeconds"/> too.</param>
/// <param name="Mistakes">The mistake that blows the bomb up.</param>
/// <param name="GroupSeconds">Three or more players: time for the first bomb, which has at least a puzzle for each on a team.</param>
/// <param name="TeamMax">The most players on one bomb; more have to be two teams.</param>
public sealed record DefuseSettings(int Bombs = 3, int Seconds = 180, int MoreSeconds = 40, int Mistakes = 3, int GroupSeconds = 180, int TeamMax = 6);

/// <summary>One puzzle as one player sees it; the halves the player does not have are empty.</summary>
/// <param name="Done">How many presses of a longer answer are in.</param>
/// <param name="Place">Maze: the cell we are in, for the bomb's side.</param>
public sealed record DefusePuzzle(DefuseKind Kind, bool Solved, ImmutableArray<int> Shown, ImmutableArray<int> Manual,
    ImmutableArray<WireRule> Rules, int Done, int Place, DefuseSide Side = DefuseSide.None);

/// <summary>How a bomb ended. With two teams: the bomb that decided it, defused by the winner or blown up on the other team.</summary>
/// <param name="Winner">Two teams: who took the bomb; null when both blew up at once.</param>
public sealed record DefusedBomb(bool Defused, int SecondsLeft, int Mistakes, int? Winner = null);

/// <param name="Bomb">The bomb being defused, or the one about to start, from 1.</param>
/// <param name="HolderId">Two players: who has the bomb; the other one has the instructions. Null in a group.</param>
/// <param name="SecondsLeft">On the bomb's clock when this view was made.</param>
/// <param name="Speed">How fast that clock runs: 1, and faster after every mistake.</param>
/// <param name="PlayerIds">Those still in the game.</param>
/// <param name="Teams">One team, or two that race; a team's points are the bombs it took.</param>
/// <param name="Solved">How many puzzles each team has solved.</param>
public sealed record DefuseView(
    DefuseStage Stage,
    int Bomb,
    int Bombs,
    string? HolderId,
    int Mistakes,
    int MaxMistakes,
    double SecondsLeft,
    double Speed,
    ImmutableArray<string> PlayerIds,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<DefusePuzzle> Puzzles,
    ImmutableArray<DefusedBomb> Played,
    ImmutableArray<MapTeam> Teams,
    int? MyTeam,
    ImmutableArray<int> Solved,
    ImmutableArray<int> WinnerTeams);

public sealed class DefuseRuleException(string message) : Exception(message);

/// <summary>
/// «Կտրիր լարը» (Defuse). For two: one phone is a bomb with puzzles on it, the other has the instructions, and the two
/// talk each other through it before the clock runs out; they swap phones after every bomb. In a group every phone has
/// its own piece of the bomb and the instructions for someone else's, and nobody is told whose. A mistake speeds the
/// clock up, the last allowed one blows the bomb up. The puzzles and their instructions are made up every time. One
/// team wins or loses together; two teams race on the same kinds of puzzles, each with its own version, so there is
/// nothing to overhear: who defuses first takes the bomb, and so does who is left when the other blows up.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class DefuseGame : IPlaysCards
{
    public const int MinPlayers = 2, TwoTeamsFrom = 4;
    public const int FirstPuzzles = 3, MostPuzzles = 5;
    public const int WireColors = 5, LampColors = 4;
    /// <summary>A face is hair * 9 + eyes * 3 + mouth, three of each.</summary>
    public const int Faces = 27, Column = 5;
    public const int MazeSize = 5;
    public const int Shapes = 8, Signals = 6, SignalLength = 4, Words = 8;
    public const int MemoryRounds = 4, MemoryButtons = 4;
    public const int LockColumns = 4, LockPictures = 8, LockCodes = 8;
    public const int Fruits = 8, FruitsLeft = 3;
    public const int Suspects = 9;
    public const int HardSeconds = 30, MostHard = 2;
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
        public string Holder { get; set; } = "";
        public string Reader { get; set; } = "";
    }

    private sealed class Team(int index, List<string> ids)
    {
        public int Index { get; } = index;
        public List<string> Ids { get; } = ids;
        public List<Puzzle> Puzzles { get; set; } = [];
        public int Mistakes { get; set; }
        public double Left { get; set; }
        public DateTimeOffset Since { get; set; }
        /// <summary>When each player last slipped.</summary>
        public Dictionary<string, DateTimeOffset> Slips { get; } = [];
        public int Wins { get; set; }

        public double Speed => 1 + Mistakes * FasterPerMistake;
        public double LeftAt(DateTimeOffset now) => Math.Max(0, Left - (now - Since).TotalSeconds * Speed);
    }

    private readonly ImmutableArray<Player> players;
    private readonly DefuseSettings settings;
    private readonly Random random;
    private readonly List<DefuseKind> easyBag = [], hardBag = [];
    private readonly HashSet<string> ready = [];
    private readonly List<DefusedBomb> played = [];
    private readonly int first;
    private ImmutableArray<Team> teams;

    public DefuseStage Stage { get; private set; }
    public int Bomb { get; private set; } = 1;

    public DefuseGame(IEnumerable<Player> players, DefuseSettings settings, int seed)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new DefuseRuleException($"At least {MinPlayers} players are needed.");
        if (this.players.Length > settings.TeamMax * 2) throw new DefuseRuleException($"At most {settings.TeamMax * 2} players.");
        if (settings.Bombs is < 1 or > 10) throw new DefuseRuleException("1 to 10 bombs.");
        this.settings = settings;
        random = new Random(seed);
        first = random.Next(this.players.Length);
        Split(MinTeams(this.players.Length, settings));
        Stage = this.players.Length < TwoTeamsFrom ? DefuseStage.Ready : DefuseStage.Teams;
    }

    /// <summary>Too many for one bomb have to be two teams.</summary>
    public static int MinTeams(int players, DefuseSettings settings) => players > settings.TeamMax && players >= TwoTeamsFrom ? 2 : 1;

    public IEnumerable<string> PlayedCardIds => [];

    private bool Pair => players.Length == 2;
    private string HolderId => players[(first + Bomb - 1) % 2].Id;
    private IEnumerable<string> Present => teams.SelectMany(t => t.Ids);

    /// <summary>Before the start: everyone on one bomb, or at random into two even teams.</summary>
    public void Shuffle(int count)
    {
        if (Stage != DefuseStage.Teams) throw new DefuseRuleException("The teams are set.");
        if (count < MinTeams(players.Length, settings) || count > 2) throw new DefuseRuleException("One team or two, and not too many on one bomb.");
        Split(count);
    }

    private void Split(int count) => teams = [.. Engine.Teams.Split(players.Select(p => p.Id), count, random).Select((ids, i) => new Team(i, ids))];

    public void Begin()
    {
        if (Stage != DefuseStage.Teams) throw new DefuseRuleException("The game has started.");
        Stage = DefuseStage.Ready;
    }

    /// <summary>I know what to do; once everyone is ready the clock starts. Someone who had left is back in with this.</summary>
    public void Ready(string playerId, DateTimeOffset now)
    {
        RequirePlayer(playerId);
        if (Stage != DefuseStage.Ready) return;
        if (!Present.Contains(playerId)) teams.MinBy(t => t.Ids.Count)!.Ids.Add(playerId);
        ready.Add(playerId);
        StartWhenReady(now);
    }

    private void StartWhenReady(DateTimeOffset now)
    {
        if (!Present.All(ready.Contains)) return;
        ready.Clear();
        // At least a puzzle each in a group, the same number for both teams.
        var more = Math.Min(MostPuzzles - FirstPuzzles, Bomb - 1);
        var kinds = NextKinds(Math.Max(FirstPuzzles, Pair ? 0 : teams.Max(t => t.Ids.Count)) + more).ToList();
        foreach (var team in teams)
        {
            team.Puzzles = [.. kinds.Select(Make)];
            Deal(team);
            team.Mistakes = 0;
            team.Slips.Clear();
            team.Left = (Pair ? settings.Seconds : settings.GroupSeconds) + more * settings.MoreSeconds + kinds.Count(IsHard) * HardSeconds;
            team.Since = now;
        }
        Stage = DefuseStage.Defusing;
    }

    /// <summary>Who has which half: in a group the pieces go round the team, each with its instructions on another phone.</summary>
    private void Deal(Team team)
    {
        var order = team.Ids.OrderBy(_ => random.Next()).ToList();
        var shift = 0;
        for (var i = 0; i < team.Puzzles.Count; i++)
        {
            if (i % order.Count == 0) shift = random.Next(1, order.Count);
            var p = team.Puzzles[i];
            (p.Holder, p.Reader) = Pair ? (HolderId, players.First(x => x.Id != HolderId).Id) : (order[i % order.Count], order[(i + shift) % order.Count]);
        }
    }

    /// <summary>
    /// A player left for good: in a group the pieces on that phone go to teammates, who need to be two at least; else
    /// the game is over. Two players stay as they are: the other one waits, or ends the game.
    /// </summary>
    public void Leave(string playerId, DateTimeOffset now)
    {
        if (Pair || Stage == DefuseStage.Ended || teams.FirstOrDefault(t => t.Ids.Contains(playerId)) is not { } team) return;
        team.Ids.Remove(playerId);
        ready.Remove(playerId);
        if (team.Ids.Count < MinPlayers) { End(); return; }
        string Other(string not, Func<Puzzle, string> job) =>
            team.Ids.Where(id => id != not).MinBy(id => team.Puzzles.Count(p => !p.Solved && job(p) == id))!;
        foreach (var p in team.Puzzles)
        {
            if (p.Holder == playerId) p.Holder = Other(p.Reader, x => x.Holder);
            else if (p.Reader == playerId) p.Reader = Other(p.Holder, x => x.Reader);
        }
        if (Stage == DefuseStage.Ready) StartWhenReady(now);
    }

    /// <summary>One press on a puzzle; see <see cref="DefuseKind"/> for what <paramref name="value"/> is.</summary>
    public void Press(string playerId, int puzzle, int value, DateTimeOffset now)
    {
        RequirePlayer(playerId);
        // A tap that crossed the end of the bomb, or a second tap on the way: nothing to do.
        if (Stage != DefuseStage.Defusing || teams.FirstOrDefault(t => t.Ids.Contains(playerId)) is not { } team) return;
        if (puzzle < 0 || puzzle >= team.Puzzles.Count || team.Puzzles[puzzle].Solved) return;
        if (team.LeftAt(now) <= 0) { Finish(team, false, now); return; }
        if (team.Slips.TryGetValue(playerId, out var slip) && now - slip < Grace) return;
        var p = team.Puzzles[puzzle];
        if (playerId != p.Holder) throw new DefuseRuleException("This piece is on another phone.");

        bool right;
        switch (p.Kind)
        {
            case DefuseKind.Maze:
                if (value is < 0 or > 3) throw new DefuseRuleException("Go up, right, down or left.");
                right = (p.Manual[p.Place] & 1 << value) == 0;
                if (right) p.Place += Step(value);
                p.Solved = p.Place == p.Shown[0];
                break;
            case DefuseKind.Button:
                // The phone says what its clock showed; ours only checks that it is about right.
                right = p.Solved = value % 10 == p.Answer[0] && Math.Abs(value - team.LeftAt(now)) < 4;
                break;
            case DefuseKind.Scales:
                int Weight(IEnumerable<int> fruits) => fruits.Sum(f => p.Manual[f]);
                right = p.Solved = Weight(p.Shown.Skip(FruitsLeft).Where((_, i) => (value & 1 << i) != 0)) == Weight(p.Shown.Take(FruitsLeft));
                break;
            default:
                right = value == p.Answer[p.Done];
                if (right) p.Done++;
                p.Solved = p.Done == p.Answer.Length;
                break;
        }

        if (!right)
        {
            team.Left = team.LeftAt(now);
            team.Since = team.Slips[playerId] = now;
            team.Mistakes++;
        }
        if (team.Mistakes >= settings.Mistakes) Finish(team, false, now);
        else if (team.Puzzles.All(x => x.Solved)) Finish(team, true, now);
    }

    /// <summary>A phone's clock is at zero. Too early by ours does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == DefuseStage.Defusing && teams.FirstOrDefault(t => t.LeftAt(now) <= 0) is { } team) Finish(team, false, now);
    }

    public void End() => Stage = DefuseStage.Ended;

    /// <summary>The bomb is over for both teams as soon as it is for one.</summary>
    private void Finish(Team team, bool defused, DateTimeOffset now)
    {
        var winner = defused ? team : teams.FirstOrDefault(t => t != team && t.LeftAt(now) > 0);
        if (winner is not null) winner.Wins++;
        played.Add(new(defused, (int)Math.Ceiling(team.LeftAt(now)), team.Mistakes, teams.Length > 1 ? winner?.Index : null));
        foreach (var t in teams) t.Puzzles = [];
        if (Bomb >= settings.Bombs) { Stage = DefuseStage.Ended; return; }
        Bomb++;
        Stage = DefuseStage.Ready;
    }

    public static bool IsHard(DefuseKind kind) => kind >= DefuseKind.Memory;

    /// <summary>A hard puzzle on the first bomb and two on every later one, among the easy ones.</summary>
    private IEnumerable<DefuseKind> NextKinds(int count)
    {
        var hard = Math.Min(MostHard, Bomb);
        return Draw(easyBag, false, count - hard).Concat(Draw(hardBag, true, hard)).OrderBy(_ => random.Next());
    }

    /// <summary>Different kinds, and every one once before any comes again.</summary>
    private List<DefuseKind> Draw(List<DefuseKind> bag, bool hard, int count)
    {
        List<DefuseKind> kinds = [];
        while (kinds.Count < count)
        {
            if (bag.All(kinds.Contains))
                bag.AddRange(Enum.GetValues<DefuseKind>().Where(k => IsHard(k) == hard).OrderBy(_ => random.Next()));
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
        DefuseKind.Maze => Maze(),
        DefuseKind.Switches => Switches(),
        DefuseKind.Number => Number(),
        DefuseKind.Difference => Difference(),
        DefuseKind.Signal => Signal(),
        DefuseKind.Words => WordButtons(),
        DefuseKind.Memory => Memory(),
        DefuseKind.Lock => Lock(),
        DefuseKind.Scales => Scales(),
        _ => Suspect(),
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

    private Puzzle Memory()
    {
        List<int> shown = [], manual = [], pressed = [];
        for (var round = 0; round < MemoryRounds; round++)
        {
            // Nothing to look back at in the first round; the last two are only about what was pressed before.
            var rules = Enumerable.Range(0, MemoryButtons * 4)
                .Where(r => (MemoryRule)(r / 4) is MemoryRule.Place or MemoryRule.Number ? round < 2 : r % 4 < round)
                .OrderBy(_ => random.Next()).Take(MemoryButtons).ToArray();
            var screen = random.Next(MemoryButtons);
            var buttons = Shuffled(MemoryButtons);
            var (rule, n) = ((MemoryRule)(rules[screen] / 4), rules[screen] % 4);
            pressed.Add(rule switch
            {
                MemoryRule.Place => n,
                MemoryRule.Number => Array.IndexOf(buttons, n),
                MemoryRule.SamePlace => pressed[n],
                _ => Array.IndexOf(buttons, shown[n * (1 + MemoryButtons) + 1 + pressed[n]]),
            });
            shown.AddRange([screen, .. buttons]);
            manual.AddRange(rules);
        }
        return new(DefuseKind.Memory, [.. shown], [.. manual], [.. pressed]);
    }

    private Puzzle Lock()
    {
        int[][] columns = [.. Enumerable.Range(0, LockColumns).Select(_ => Shuffled(LockPictures)[..LockColumns])];
        var places = Some(LockColumns, LockColumns);
        List<int[]> codes = [[.. places.Select((p, c) => columns[c][p])]];
        while (codes.Count < LockCodes)
        {
            // The wrong codes fit in two or three of the columns, so asking about one is not enough.
            var code = Some(LockColumns, LockPictures);
            if (code.Where((p, c) => columns[c].Contains(p)).Count() is 2 or 3 && !codes.Any(code.SequenceEqual)) codes.Add(code);
        }
        return new(DefuseKind.Lock, [.. columns.SelectMany(c => c)], [.. codes.OrderBy(_ => random.Next()).SelectMany(c => c)],
            places.Reverse().Aggregate(0, (sum, p) => sum * LockColumns + p));
    }

    private Puzzle Scales()
    {
        while (true)
        {
            // Every fruit is there once, so putting the same ones on the right is not a way out.
            var fruits = Shuffled(Fruits);
            int[] weights = [.. Shuffled(12)[..Fruits].Select(w => w + 1)];
            var goal = fruits.Take(FruitsLeft).Sum(f => weights[f]);
            var choices = fruits[FruitsLeft..];
            var ways = Enumerable.Range(1, (1 << choices.Length) - 1).Count(bits => choices.Where((_, i) => (bits & 1 << i) != 0).Sum(f => weights[f]) == goal);
            if (ways is 1 or 2) return new(DefuseKind.Scales, [.. fruits], [.. weights]);
        }
    }

    /// <summary>Features 0 to 2 are hair, 3 to 5 eyes and 6 to 8 mouths.</summary>
    public static bool HasFeature(int face, int feature) => (feature / 3) switch { 0 => face / 9, 1 => face / 3 % 3, _ => face % 3 } == feature % 3;

    private Puzzle Suspect()
    {
        var faces = Shuffled(Faces)[..Suspects];
        var suspect = random.Next(Suspects);
        List<int> manual = [];
        for (var part = 0; part < 3; part++)
        {
            var his = Enumerable.Range(part * 3, 3).First(f => HasFeature(faces[suspect], f));
            var other = part * 3 + (his + random.Next(1, 3)) % 3;
            // Count something else than what the line tells, and something new each time.
            var countable = Enumerable.Range(0, 9).Where(f => f / 3 != part && !manual.Chunk(4).Any(l => l[0] == f) && faces.Count(x => HasFeature(x, f)) > 1).ToList();
            if (countable.Count == 0) return Suspect();
            var counted = countable[random.Next(countable.Count)];
            // The limit is right at the count, so one face missed changes the answer.
            var count = faces.Count(f => HasFeature(f, counted));
            manual.AddRange(random.Next(2) == 0 ? [counted, count, his, other] : [counted, count + 1, other, his]);
        }
        return new(DefuseKind.Suspect, [.. faces], [.. manual], suspect);
    }

    public DefuseView ForPlayer(string playerId, DateTimeOffset now)
    {
        var team = teams.FirstOrDefault(t => t.Ids.Contains(playerId));
        var best = teams.Max(t => t.Wins);
        DefusePuzzle For(Puzzle p)
        {
            var side = playerId == p.Holder ? DefuseSide.Bomb : playerId == p.Reader ? DefuseSide.Manual : DefuseSide.None;
            var (bomb, manual) = (side == DefuseSide.Bomb, side == DefuseSide.Manual);
            return new(p.Kind, p.Solved, bomb ? Visible(p) : [], manual ? p.Manual : [], manual ? p.Rules : [], p.Done, bomb ? p.Place : 0, side);
        }
        return new(
            Stage,
            Bomb,
            settings.Bombs,
            Pair ? HolderId : null,
            team?.Mistakes ?? 0,
            settings.Mistakes,
            Stage == DefuseStage.Defusing && team is not null ? team.LeftAt(now) : 0,
            team?.Speed ?? 1,
            [.. Present],
            [.. ready],
            [.. (team?.Puzzles ?? []).Select(For)],
            [.. played],
            [.. teams.Select(t => new MapTeam(t.Index, [.. t.Ids], t.Wins))],
            team?.Index,
            [.. teams.Select(t => t.Puzzles.Count(p => p.Solved))],
            [.. teams.Where(t => t.Wins == best && best > 0).Select(t => t.Index)]);
    }

    /// <summary>Only the round under way in Memory: the earlier ones are for remembering.</summary>
    private static ImmutableArray<int> Visible(Puzzle p) =>
        p.Kind == DefuseKind.Memory ? [.. p.Shown.Skip(p.Done * (1 + MemoryButtons)).Take(1 + MemoryButtons)] : p.Shown;

    private void RequirePlayer(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new DefuseRuleException("Not a player in this game.");
    }
}
