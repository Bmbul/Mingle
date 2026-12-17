using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>
/// How a bot plays «Խաչիկ-նոլիկ» (Five in a row): it looks at every five squares in a line, where either side can still make
/// its five, and takes the square worth most to it and to the other. A hard one also looks for a chain of fours that
/// can't be stopped, its own or the other's; an easy one now and then forgets to look at what the other is building.
/// </summary>
public static class FiveBot
{
    /// <summary>What a square is worth in five squares that already hold this many marks of one side only.</summary>
    private static readonly int[] Worth = [1, 12, 150, 2_000, 100_000];

    private const int Win = 100_000;

    public static int Pick(FiveView v, string me, Random random, BotLevel level = BotLevel.Medium)
    {
        var board = v.Board.ToCharArray();
        var mine = me == v.XId ? FiveGame.X : FiveGame.O;
        if (board.All(c => c == FiveGame.Empty)) return board.Length / 2;
        // As good as each other to the eye: the weaker the bot, the less it tells them apart.
        var eye = level switch { BotLevel.Easy => .5, BotLevel.Hard => .97, _ => .85 };
        var moves = Best(board, v.Size, mine, forgets: level == BotLevel.Easy && random.Next(6) == 0)
            .Select(m => (m.Square, Score: m.Score * (eye + (1 - eye) * random.NextDouble()), Sure: m.Score >= Win)).OrderByDescending(m => m.Score).ToList();
        if (level != BotLevel.Hard || moves[0].Sure) return moves[0].Square;
        if (Forced(board, v.Size, mine) is { } chain) return chain;
        // A square after which the other has no such chain, best of all one that starts a chain of mine for the next move.
        int? safe = null;
        foreach (var (square, _, _) in moves.Take(12))
        {
            board[square] = mine;
            var holds = Forced(board, v.Size, Other(mine)) is null;
            var threatens = holds && Forced(board, v.Size, mine) is not null;
            board[square] = FiveGame.Empty;
            if (threatens) return square;
            if (holds) safe ??= square;
        }
        return safe ?? moves[0].Square;
    }

    /// <summary>
    /// The first move of a chain of fours that ends in five whatever the other does: each four has one square that stops it,
    /// until one has two. Null when there is none, or not within reach.
    /// </summary>
    private static int? Forced(char[] board, int size, char mark)
    {
        var left = 400; // positions to look at
        return Chain(8);

        int? Chain(int depth)
        {
            if (depth == 0 || --left < 0) return null;
            foreach (var square in Rows(board, size, mark, 3).SelectMany(r => r).Distinct().ToList())
            {
                board[square] = mark;
                var ends = Rows(board, size, mark, 4).SelectMany(r => r).Distinct().ToList();
                var wins = ends.Count > 1;
                if (ends is [var end])
                {
                    board[end] = Other(mark);
                    // Stopping me may give the other a four of their own, and the chain is broken.
                    wins = Rows(board, size, Other(mark), 4).Count == 0 && Chain(depth - 1) is not null;
                    board[end] = FiveGame.Empty;
                }
                board[square] = FiveGame.Empty;
                if (wins) return square;
            }
            return null;
        }
    }

    /// <summary>The empty squares of every five in a line that holds this many marks of one side and none of the other.</summary>
    private static List<int[]> Rows(char[] board, int size, char mark, int have)
    {
        List<int[]> rows = [];
        Span<int> five = stackalloc int[FiveGame.InLine];
        for (var i = 0; i < board.Length; i++)
            foreach (var (dx, dy) in FiveGame.Ways)
            {
                var (x, y) = (i % size + dx * (FiveGame.InLine - 1), i / size + dy * (FiveGame.InLine - 1));
                if (x >= size || y >= size || y < 0) continue;
                var (marks, empty) = (0, 0);
                for (var n = 0; n < FiveGame.InLine; n++)
                {
                    var square = i + n * (dy * size + dx);
                    if (board[square] == mark) marks++;
                    else if (board[square] == FiveGame.Empty) five[empty++] = square;
                }
                if (marks == have && empty == FiveGame.InLine - have) rows.Add(five[..empty].ToArray());
            }
        return rows;
    }

    private static char Other(char mark) => mark == FiveGame.X ? FiveGame.O : FiveGame.X;

    private static List<(int Square, double Score)> Best(char[] board, int size, char mark, bool forgets) =>
        [.. Enumerable.Range(0, board.Length).Where(i => board[i] == FiveGame.Empty && Near(board, size, i))
            .Select(i => (Square: i, Score: Value(board, size, i, mark) * 1.2 + (forgets ? 0 : Value(board, size, i, Other(mark)))))
            .DefaultIfEmpty((Array.IndexOf(board, FiveGame.Empty), 0))];

    /// <summary>Within two squares of a mark: nothing further away matters yet.</summary>
    private static bool Near(char[] board, int size, int square)
    {
        var (x, y) = (square % size, square / size);
        for (var cy = Math.Max(0, y - 2); cy <= Math.Min(size - 1, y + 2); cy++)
            for (var cx = Math.Max(0, x - 2); cx <= Math.Min(size - 1, x + 2); cx++)
                if (board[cy * size + cx] != FiveGame.Empty) return true;
        return false;
    }

    private static int Value(char[] board, int size, int square, char mark)
    {
        var (x, y, sum) = (square % size, square / size, 0);
        foreach (var (dx, dy) in FiveGame.Ways)
            for (var from = 1 - FiveGame.InLine; from <= 0; from++)
            {
                var have = 0;
                for (var i = from; i < from + FiveGame.InLine; i++)
                {
                    var (cx, cy) = (x + i * dx, y + i * dy);
                    if (cx < 0 || cy < 0 || cx >= size || cy >= size || board[cy * size + cx] is var c && c != mark && c != FiveGame.Empty) { have = -1; break; }
                    if (c == mark) have++;
                }
                if (have >= 0) sum += Worth[have];
            }
        return sum;
    }
}
