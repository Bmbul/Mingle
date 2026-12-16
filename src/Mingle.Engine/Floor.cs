using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>
/// Ready: everyone reads the rules. Moving: pick a tile. Asking: the last one standing picks a question and who answers.
/// Answering: that player answers out loud. Result: the floor is over, with the points. Ended: final scores.
/// </summary>
public enum FloorStage { Ready, Moving, Asking, Answering, Result, Ended }

/// <param name="Floors">Floors (rounds) in a game.</param>
/// <param name="Seconds">Time to pick a tile each turn.</param>
public sealed record FloorSettings(int Floors = 3, int Seconds = 7);

/// <summary>A player on the floor. <paramref name="Bump"/>: the tile they ran for last turn and found someone else running for too.</summary>
public sealed record FloorPiece(string PlayerId, int Tile, bool Out, int? Bump);

/// <summary>A question, in the viewer's language; <paramref name="Options"/> only for "would you rather".</summary>
public sealed record FloorQuestion(string Text, ImmutableArray<string> Options);

public sealed record FloorScore(string PlayerId, int Points, int Round);

/// <param name="Turn">Counts up through the whole game, so a tap that arrives late is not taken for the next turn's.</param>
/// <param name="Columns">The floor is this wide and <paramref name="Rows"/> long; tile ids go row by row.</param>
/// <param name="Tiles">Which tiles still stand.</param>
/// <param name="Options">The tiles I can tap: to step on, or to break once I am out.</param>
/// <param name="MyPick">The tile I tapped this turn; still mine to change until everyone has.</param>
/// <param name="Crack">The tile the players who are out broke last turn.</param>
/// <param name="Talk">Whether the last one standing asks a question after each floor.</param>
/// <param name="AskerId">Who asks, from the end of a floor until the next one; when everyone fell, one of those who fell last.</param>
/// <param name="Offer">The questions to pick from, only for the one who asks.</param>
/// <param name="Scores">Best first; <see cref="FloorScore.Round"/> is what the last floor gave.</param>
public sealed record FloorView(
    FloorStage Stage,
    int Floor,
    int Floors,
    int Turn,
    int Columns,
    int Rows,
    ImmutableArray<bool> Tiles,
    ImmutableArray<FloorPiece> Pieces,
    ImmutableArray<int> Options,
    int? MyPick,
    int? Crack,
    int SecondsLeft,
    bool Talk,
    string? AskerId,
    ImmutableArray<FloorQuestion> Offer,
    FloorQuestion? Question,
    string? TargetId,
    ImmutableArray<FloorScore> Scores,
    ImmutableArray<string> Winners);

public sealed class FloorRuleException(string message) : Exception(message);

/// <summary>
/// «Փլվող հատակ» (Falling Floor): every turn all players at once pick a tile next to them, then everyone moves and the
/// tiles they left fall. Two who pick the same tile break it and stay where they were, so each turn costs the floor a
/// tile whatever happens. Who doesn't pick in time, or has no tile left to step on, falls. Players who are out tap
/// tiles too: the one most of them tapped breaks if nobody stands on it. A floor gives a point for every player you
/// outlasted, and the last one standing asks someone a question, answered out loud or skipped for a point to the one
/// who asked. Nothing on the floor is random. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class FloorGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 10;

    /// <summary>More time to find yourself on a new floor, and to see the last turn happen.</summary>
    /// <summary>The questions one person can be asked out loud: not votes and not numbers.</summary>
    public static readonly ImmutableArray<CardKind> Askable = [CardKinds.OpenQuestion, CardKinds.FinishSentence, CardKinds.WouldYouRather];

    /// <summary>Questions the last one standing picks from.</summary>
    private const int Offered = 3;

    private const int FirstTurnMore = 3, TurnMore = 1;

    private readonly ImmutableArray<string> players;
    private readonly FloorSettings settings;
    private readonly int columns, rows;
    private readonly bool[] tiles;
    private readonly int[] at; // where each seat stands, or stood
    private readonly int?[] outAt; // the turn each seat fell
    private readonly int?[] bumps;
    private readonly int[] points;
    private readonly int[] roundPoints;
    private readonly Dictionary<int, int> picks = []; // seat → tile, of those still in
    private readonly List<(int Seat, int Tile)> cracks = []; // of those who are out, in the order they tapped
    private readonly List<Card> questions; // the next ones first
    private readonly List<string> asked = [];
    private readonly bool talk;
    private int? asker, target;
    private readonly int[] asks; // questions each seat has asked
    private Card? question;
    private readonly HashSet<int> gone = []; // left the room
    private int? lastCrack;
    private DateTimeOffset deadline;

    public FloorStage Stage { get; private set; } = FloorStage.Ready;
    public int Floor { get; private set; } = 1;
    public int Turn { get; private set; }
    public IEnumerable<string> PlayedCardIds => asked;

    /// <param name="cards">Questions for the last one standing; with none everyone can read, there is no asking.</param>
    public FloorGame(IEnumerable<Player> players, FloorSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
    {
        var all = players.ToList();
        this.players = [.. all.Select(p => p.Id)];
        questions = [.. (cards ?? []).Where(c => Askable.Contains(c.Kind) && all.All(p => c.Supports(p.Lang))).DistinctBy(c => c.Id).Freshest(fresh, new Random(seed))];
        talk = questions.Count > 0;
        if (this.players.Length is < MinPlayers or > MaxPlayers) throw new FloorRuleException($"{MinPlayers} to {MaxPlayers} players.");
        if (settings.Floors is < 1 or > 10) throw new FloorRuleException("1 to 10 floors.");
        this.settings = settings;
        (columns, rows) = SizeFor(this.players.Length);
        tiles = new bool[columns * rows];
        asks = new int[this.players.Length];
        (at, outAt, bumps, points, roundPoints) = (new int[this.players.Length], new int?[this.players.Length], new int?[this.players.Length], new int[this.players.Length], new int[this.players.Length]);
        Lay();
    }

    /// <summary>About nine turns of tiles for everyone; longer rather than wider, so a finger still hits a tile on a phone.</summary>
    public static (int Columns, int Rows) SizeFor(int players) => players switch { <= 2 => (5, 5), <= 4 => (6, 7), <= 6 => (7, 8), <= 8 => (8, 9), _ => (8, 11) };

    /// <summary>The tiles around a tile, corners too.</summary>
    public static IEnumerable<int> Around(int tile, int columns, int rows)
    {
        var (row, col) = (tile / columns, tile % columns);
        for (var r = Math.Max(0, row - 1); r <= Math.Min(rows - 1, row + 1); r++)
            for (var c = Math.Max(0, col - 1); c <= Math.Min(columns - 1, col + 1); c++)
                if (r != row || c != col) yield return r * columns + c;
    }

    /// <summary>Everyone has read the rules: the first turn.</summary>
    public void Begin(DateTimeOffset now)
    {
        if (Stage != FloorStage.Ready) throw new FloorRuleException("It has already started.");
        NextTurn(now, FirstTurnMore);
    }

    /// <summary>The tile I step on, or, once I am out, the one to break. Can be changed until the turn ends.</summary>
    /// <param name="turn">The turn the player was looking at; a tap for a turn that is over is dropped.</param>
    public void Pick(string playerId, int turn, int tile, DateTimeOffset now)
    {
        var seat = Seat(playerId);
        if (Stage != FloorStage.Moving || turn != Turn) return;
        if (!Options(seat).Contains(tile)) throw new FloorRuleException("Not that tile.");
        if (outAt[seat] is not null)
        {
            cracks.RemoveAll(c => c.Seat == seat);
            cracks.Add((seat, tile));
            return;
        }
        picks[seat] = tile;
        SettleWhenPicked(now);
    }

    /// <summary>Time is up: who has not picked falls.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage != FloorStage.Moving || now < deadline.AddSeconds(-1)) return;
        Settle(now);
    }

    /// <summary>The last one standing (or one of the last to fall) asks: one of the offered questions, and who answers it.</summary>
    public void Ask(string playerId, int offered, string targetId)
    {
        if (Stage != FloorStage.Asking || Seat(playerId) != asker) throw new FloorRuleException("Not your question to ask.");
        var to = Seat(targetId);
        if (to == asker || gone.Contains(to)) throw new FloorRuleException("Ask someone else.");
        if (offered < 0 || offered >= Offer.Count()) throw new FloorRuleException("No such question.");
        (target, question) = (to, questions[offered]);
        // The ones not asked come back after all the others.
        var passed = Offer.Where(c => c != question).ToList();
        questions.RemoveRange(0, passed.Count + 1);
        questions.AddRange(passed);
        asked.Add(question.Id);
        asks[asker!.Value]++;
        Stage = FloorStage.Answering;
    }

    /// <summary>The question was answered out loud, says either of the two; or the one who was asked skips it, for a point to the other.</summary>
    public void Answered(string playerId, bool skip)
    {
        var seat = Seat(playerId);
        if (Stage != FloorStage.Answering || seat != target && (skip || seat != asker)) throw new FloorRuleException("Not your question.");
        if (skip)
        {
            points[asker!.Value]++;
            roundPoints[asker.Value]++;
        }
        Stage = FloorStage.Result;
    }

    /// <summary>On without the question: whoever should ask or answer is not there.</summary>
    public void DropQuestion()
    {
        if (Stage is FloorStage.Asking or FloorStage.Answering) Stage = FloorStage.Result;
    }

    private IEnumerable<Card> Offer => questions.Take(Offered);

    /// <summary>Everyone has seen the points: a new floor, or the end after the last.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != FloorStage.Result) throw new FloorRuleException("Not the time for that.");
        if (Floor >= settings.Floors) { Stage = FloorStage.Ended; return; }
        Floor++;
        Lay();
        NextTurn(now, FirstTurnMore);
    }

    /// <summary>A player left for good: they fall, and the next floors start without them. One player alone ends the game.</summary>
    public void Leave(string playerId, DateTimeOffset now)
    {
        if (Stage == FloorStage.Ended || players.IndexOf(playerId) is not (var seat and >= 0)) return;
        gone.Add(seat);
        picks.Remove(seat);
        if (players.Length - gone.Count < MinPlayers) Stage = FloorStage.Ended;
        else if (Stage == FloorStage.Moving) SettleWhenPicked(now);
        else if (Stage == FloorStage.Ready) outAt[seat] = 0;
        else if (seat == asker || seat == target) DropQuestion();
    }

    public void End() => Stage = FloorStage.Ended;

    /// <summary>The most points; nobody when everyone is level.</summary>
    public ImmutableArray<string> Winners => points.Min() == points.Max() ? [] : [.. players.Where((_, i) => points[i] == points.Max())];

    private IEnumerable<int> In => Enumerable.Range(0, players.Length).Where(i => outAt[i] is null);

    /// <summary>A whole floor, with everyone spread evenly along its edge; the places move on with each floor.</summary>
    private void Lay()
    {
        Array.Fill(tiles, true);
        for (var i = 0; i < outAt.Length; i++) outAt[i] = gone.Contains(i) ? 0 : null;
        Array.Clear(bumps);
        Array.Clear(roundPoints);
        lastCrack = null;
        (asker, target, question) = (null, null, null);
        var edge = 2 * (columns + rows) - 4;
        for (var i = 0; i < at.Length; i++) at[i] = Edge((i * edge / at.Length + (Floor - 1) * 2) % edge);
    }

    /// <summary>The tile this many steps clockwise along the edge from the top left corner.</summary>
    private int Edge(int step)
    {
        var (right, down) = (columns - 1, rows - 1);
        var (row, col) = step < right ? (0, step) : step < right + down ? (step - right, right)
            : step < 2 * right + down ? (down, 2 * right + down - step) : (2 * (right + down) - step, 0);
        return row * columns + col;
    }

    private IEnumerable<int> Options(int seat)
    {
        var taken = In.Select(i => at[i]).ToHashSet();
        return (outAt[seat] is null ? Around(at[seat], columns, rows) : Enumerable.Range(0, tiles.Length)).Where(t => tiles[t] && !taken.Contains(t));
    }

    private void NextTurn(DateTimeOffset now, int more)
    {
        Turn++;
        picks.Clear();
        cracks.Clear();
        deadline = now.AddSeconds(settings.Seconds + more);
        Stage = FloorStage.Moving;
    }

    private void SettleWhenPicked(DateTimeOffset now)
    {
        if (In.All(s => picks.ContainsKey(s) || gone.Contains(s))) Settle(now);
    }

    private void Settle(DateTimeOffset now)
    {
        Array.Clear(bumps);
        var moving = In.ToList();
        foreach (var seat in moving.Where(s => !picks.ContainsKey(s))) Drop(seat);
        foreach (var (tile, seats) in picks.GroupBy(p => p.Value).Select(g => (g.Key, g.Select(p => p.Key).ToList())))
        {
            if (seats is [var alone])
            {
                tiles[at[alone]] = false;
                at[alone] = tile;
                continue;
            }
            tiles[tile] = false;
            foreach (var seat in seats) bumps[seat] = tile;
        }
        // The tile most of those who are out tapped, the first tapped of equals; someone standing there saves it.
        lastCrack = cracks.Count == 0 ? null : cracks.GroupBy(c => c.Tile).MaxBy(g => g.Count())!.Key;
        if (lastCrack is { } crack)
        {
            if (tiles[crack] && In.All(i => at[i] != crack)) tiles[crack] = false;
            else lastCrack = null;
        }
        foreach (var seat in In.Where(s => !Options(s).Any()).ToList()) Drop(seat);
        if (In.Count() > 1) { NextTurn(now, TurnMore); return; }
        for (var i = 0; i < points.Length; i++)
        {
            roundPoints[i] = outAt.Count(o => o < (outAt[i] ?? int.MaxValue));
            points[i] += roundPoints[i];
        }
        // The last few fell together: of them, whoever has asked least, then whoever has fewer points, then by turns.
        asker = Enumerable.Range(0, points.Length).Where(i => !gone.Contains(i)).OrderByDescending(i => outAt[i] ?? int.MaxValue)
            .ThenBy(i => asks[i]).ThenBy(i => points[i]).ThenBy(i => (i + Floor) % points.Length).Cast<int?>().FirstOrDefault();
        Stage = asker is not null && questions.Count > 0 ? FloorStage.Asking : FloorStage.Result;
    }

    private void Drop(int seat)
    {
        outAt[seat] = Turn;
        tiles[at[seat]] = false;
    }

    private int Seat(string playerId) =>
        players.IndexOf(playerId) is var i and >= 0 ? i : throw new FloorRuleException("Not a player in this game.");

    public FloorView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var seat = players.IndexOf(playerId); // someone who came in later only watches
        var moving = Stage == FloorStage.Moving;
        FloorQuestion Read(Card card)
        {
            var text = card.TextFor(lang);
            return new(text.Text, text.Options);
        }
        return new(
            Stage,
            Floor,
            settings.Floors,
            Turn,
            columns,
            rows,
            [.. tiles],
            [.. players.Select((p, i) => new FloorPiece(p, at[i], outAt[i] is not null, bumps[i])).Where((_, i) => !gone.Contains(i))],
            moving && seat >= 0 ? [.. Options(seat)] : [],
            seat < 0 ? null : picks.TryGetValue(seat, out var mine) ? mine : cracks.Where(c => c.Seat == seat).Select(c => (int?)c.Tile).FirstOrDefault(),
            lastCrack,
            moving ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : 0,
            talk,
            asker is { } a ? players[a] : null,
            Stage == FloorStage.Asking && seat == asker ? [.. Offer.Select(Read)] : [],
            question is null ? null : Read(question),
            target is { } t ? players[t] : null,
            [.. players.Select((p, i) => new FloorScore(p, points[i], roundPoints[i])).OrderByDescending(s => s.Points)],
            Stage == FloorStage.Ended ? Winners : []);
    }
}
