using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Seconds">For one move; late, and the turn is lost.</param>
/// <param name="Size">Squares along each side of the board.</param>
public sealed record FiveSettings(int Rounds = 3, int Seconds = 30, int Size = 25);

/// <param name="Board">A letter for each square, row after row: X, O, or a dot for an empty one.</param>
/// <param name="Last">The square of the last move.</param>
/// <param name="Line">The squares of the winning line, once there is one.</param>
/// <param name="TurnId">Whose move it is.</param>
public sealed record FiveView(int Size, string Board, int? Last, ImmutableArray<int> Line, string XId, string OId, string? TurnId) : StandingView;

/// <summary>
/// «Խաչիկ-նոլիկ» (Five in a row): two players put X and O on a big board in turn, and the first with five or more in a
/// line, straight or diagonal, wins the round. Who goes first has the better chances, so the one who lost starts the next
/// round. The games end early once nobody can catch up.
/// </summary>
public sealed class FiveGame : LastStandingGame
{
    public const int Players = 2;
    public const int InLine = 5;
    public const char Empty = '.', X = 'X', O = 'O';

    /// <summary>One step along each of the four lines through a square.</summary>
    public static readonly ImmutableArray<(int Dx, int Dy)> Ways = [(1, 0), (0, 1), (1, 1), (1, -1)];

    private readonly FiveSettings settings;
    private readonly char[] board;
    private int starter, current;
    private int? last;
    private ImmutableArray<int> line = [];

    public FiveGame(IEnumerable<Player> players, FiveSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Rounds, cards, seed, fresh)
    {
        if (Seats != Players) throw new StandingRuleException("This game is for 2 players.");
        this.settings = settings;
        board = new char[settings.Size * settings.Size];
        starter = new Random(seed).Next(Players);
        Lay();
    }

    protected override void Lay()
    {
        Array.Fill(board, Empty);
        (last, line, current) = (null, [], starter);
    }

    protected override void FirstTurn(DateTimeOffset now) => NextTurn(now, settings.Seconds);

    protected override IEnumerable<int> Options(int seat) => seat == current ? Enumerable.Range(0, board.Length).Where(i => board[i] == Empty) : [];

    protected override void SettleWhenPicked(DateTimeOffset now)
    {
        if (Picks.ContainsKey(current)) Settle(now);
    }

    /// <summary>The move, or none when time ran out.</summary>
    protected override void Settle(DateTimeOffset now)
    {
        var other = 1 - current;
        if (Picks.TryGetValue(current, out var square))
        {
            board[square] = Mark(current);
            last = square;
            line = LineThrough(board, settings.Size, square);
            if (!line.IsEmpty)
            {
                Fall(other);
                starter = other;
                FinishRound(now);
                return;
            }
            if (!board.Contains(Empty))
            {
                starter = 1 - starter;
                FinishRound(now); // nobody fell, so nobody gets a point
                return;
            }
        }
        current = other;
        NextTurn(now, settings.Seconds);
    }

    /// <summary>The line of five or more through this square, or nothing.</summary>
    public static ImmutableArray<int> LineThrough(ReadOnlySpan<char> board, int size, int square)
    {
        var (x, y, mark) = (square % size, square / size, board[square]);
        foreach (var (dx, dy) in Ways)
        {
            var found = ImmutableArray.CreateBuilder<int>();
            var (cx, cy) = (x, y);
            while (Is(board, cx - dx, cy - dy)) (cx, cy) = (cx - dx, cy - dy);
            for (; Is(board, cx, cy); (cx, cy) = (cx + dx, cy + dy)) found.Add(cy * size + cx);
            if (found.Count >= InLine) return found.ToImmutable();
        }
        return [];

        bool Is(ReadOnlySpan<char> b, int cx, int cy) => cx >= 0 && cy >= 0 && cx < size && cy < size && b[cy * size + cx] == mark;
    }

    private static char Mark(int seat) => seat == 0 ? X : O;

    /// <summary>The one behind can't catch up any more, so the rounds left would change nothing.</summary>
    private bool Decided => Stage == StandingStage.Result && Math.Abs(PointsOf(0) - PointsOf(1)) > settings.Rounds - Round;

    public override void Next(DateTimeOffset now)
    {
        if (Decided) End();
        else base.Next(now);
    }

    public FiveView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var view = Fill(new FiveView(settings.Size, new string(board), last, line, PlayerId(0), PlayerId(1),
            Stage == StandingStage.Playing ? PlayerId(current) : null), playerId, lang, now);
        // The board says which squares are free, so they are not all sent again.
        return view with { Options = [], Rounds = Decided ? Round : view.Rounds };
    }
}
