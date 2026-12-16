using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Floors">Floors (rounds) in a game.</param>
/// <param name="Seconds">Time to pick a tile each turn.</param>
public sealed record FloorSettings(int Floors = 3, int Seconds = 7);

/// <summary>A player on the floor. <paramref name="Bump"/>: the tile they ran for last turn and found someone else running for too.</summary>
public sealed record FloorPiece(string PlayerId, int Tile, bool Out, int? Bump);

/// <summary>Its <see cref="StandingView.Options"/> are the tiles to step on, or to break once I am out.</summary>
/// <param name="Columns">The floor is this wide and <paramref name="Rows"/> long; tile ids go row by row.</param>
/// <param name="Tiles">Which tiles still stand.</param>
/// <param name="Crack">The tile the players who are out broke last turn.</param>
public sealed record FloorView(int Columns, int Rows, ImmutableArray<bool> Tiles, ImmutableArray<FloorPiece> Pieces, int? Crack) : StandingView;

/// <summary>
/// «Փլվող հատակ» (Falling Floor): every turn all players at once pick a tile next to them, then everyone moves and the
/// tiles they left fall. Two who pick the same tile break it and stay where they were, so each turn costs the floor a
/// tile whatever happens. Who doesn't pick in time, or has no tile left to step on, falls. Players who are out tap
/// tiles too: the one most of them tapped breaks if nobody stands on it. Nothing on the floor is random.
/// </summary>
public sealed class FloorGame : LastStandingGame
{
    /// <summary>More time to find yourself on a new floor, and to see the last turn happen.</summary>
    private const int FirstTurnMore = 3, TurnMore = 1;

    private readonly FloorSettings settings;
    private readonly int columns, rows;
    private readonly bool[] tiles;
    private readonly int[] at; // where each seat stands, or stood
    private readonly int?[] bumps;
    private readonly List<(int Seat, int Tile)> cracks = []; // of those who are out, in the order they tapped
    private int? lastCrack;

    public FloorGame(IEnumerable<Player> players, FloorSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Floors, cards, seed, fresh)
    {
        this.settings = settings;
        (columns, rows) = SizeFor(Seats);
        tiles = new bool[columns * rows];
        (at, bumps) = (new int[Seats], new int?[Seats]);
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

    /// <summary>A whole floor, with everyone spread evenly along its edge; the places move on with each floor.</summary>
    protected override void Lay()
    {
        Array.Fill(tiles, true);
        Array.Clear(bumps);
        lastCrack = null;
        var edge = 2 * (columns + rows) - 4;
        for (var i = 0; i < at.Length; i++) at[i] = Edge((i * edge / at.Length + (Round - 1) * 2) % edge);
    }

    /// <summary>The tile this many steps clockwise along the edge from the top left corner.</summary>
    private int Edge(int step)
    {
        var (right, down) = (columns - 1, rows - 1);
        var (row, col) = step < right ? (0, step) : step < right + down ? (step - right, right)
            : step < 2 * right + down ? (down, 2 * right + down - step) : (2 * (right + down) - step, 0);
        return row * columns + col;
    }

    protected override void FirstTurn(DateTimeOffset now) => NextStep(now, FirstTurnMore);

    private void NextStep(DateTimeOffset now, int more)
    {
        cracks.Clear();
        NextTurn(now, settings.Seconds + more);
    }

    protected override IEnumerable<int> Options(int seat)
    {
        var taken = In.Select(i => at[i]).ToHashSet();
        return (IsIn(seat) ? Around(at[seat], columns, rows) : Enumerable.Range(0, tiles.Length)).Where(t => tiles[t] && !taken.Contains(t));
    }

    protected override void PickOut(int seat, int tile)
    {
        cracks.RemoveAll(c => c.Seat == seat);
        cracks.Add((seat, tile));
    }

    protected override int? OutPick(int seat) => cracks.Where(c => c.Seat == seat).Select(c => (int?)c.Tile).FirstOrDefault();

    protected override void Settle(DateTimeOffset now)
    {
        Array.Clear(bumps);
        foreach (var seat in In.Where(s => !Picks.ContainsKey(s)).ToList()) Drop(seat);
        foreach (var (tile, seats) in Picks.GroupBy(p => p.Value).Select(g => (g.Key, g.Select(p => p.Key).ToList())))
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
        if (In.Count() > 1) NextStep(now, TurnMore);
        else FinishRound();
    }

    private void Drop(int seat)
    {
        Fall(seat);
        tiles[at[seat]] = false;
    }

    public FloorView ForPlayer(string playerId, Lang lang, DateTimeOffset now) =>
        Fill(new FloorView(columns, rows, [.. tiles], ForEachHere((p, i) => new FloorPiece(p, at[i], !IsIn(i), bumps[i])), lastCrack), playerId, lang, now);
}
