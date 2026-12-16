using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>
/// How a bot plays «Փլվող հատակ» (Falling Floor): for each tile it could step on, it plays the floor to the end many
/// times in its head with everyone stepping at random, and takes the tile after which it most often outlasts the others.
/// It knows only what its view shows, the same as any player.
/// </summary>
public static class FloorBot
{
    /// <summary>How many floors it plays in its head for each tile: with none, any tile will do.</summary>
    private static int Tries(BotLevel level) => level switch { BotLevel.Easy => 0, BotLevel.Hard => 60, _ => 4 };

    public static int Pick(FloorView v, string me, Random random, BotLevel level = BotLevel.Medium)
    {
        var standing = v.Pieces.Where(p => !p.Out).OrderBy(p => p.PlayerId == me ? 0 : 1).Select(p => p.Tile).ToArray(); // me first
        return v.Options.MaxBy(option => Enumerable.Range(0, Tries(level)).Sum(_ => Play(v, standing, option, random)) + random.NextDouble() / 100);
    }

    /// <summary>One floor to its end, my first step given: the part of the others I outlast, falling together counting half.</summary>
    private static double Play(FloorView v, int[] standing, int first, Random random)
    {
        var free = v.Tiles.ToArray();
        foreach (var t in standing) free[t] = false;
        var at = standing.ToList(); // me at 0 until I fall
        var others = at.Count - 1.0;
        var fell = 0;
        for (var turn = 0; ; turn++)
        {
            var to = at.Select((t, i) => turn == 0 && i == 0 ? first : Step(free, v, t, random)).ToList();
            foreach (var t in to) if (t >= 0) free[t] = false; // stepped on, or broken by two at once
            var next = Enumerable.Range(0, at.Count).Select(i => to.Count(t => t == to[i]) > 1 ? at[i] : to[i]).ToList();
            var falls = next.Select((t, i) => to[i] < 0 || !FloorGame.Around(t, v.Columns, v.Rows).Any(n => free[n])).ToList();
            var now = falls.Skip(1).Count(f => f);
            if (falls[0]) return (fell + now / 2.0) / others;
            fell += now;
            at = [.. next.Where((_, i) => !falls[i])];
            if (at.Count == 1) return 1;
        }
    }

    /// <summary>A free tile next to this one; most often the one with the most ways on, as a person would. −1 with none.</summary>
    private static int Step(bool[] free, FloorView v, int from, Random random)
    {
        var near = FloorGame.Around(from, v.Columns, v.Rows).Where(t => free[t]).ToArray();
        if (near.Length == 0) return -1;
        var (a, b) = (near[random.Next(near.Length)], near[random.Next(near.Length)]);
        return FloorGame.Around(a, v.Columns, v.Rows).Count(t => free[t]) >= FloorGame.Around(b, v.Columns, v.Rows).Count(t => free[t]) ? a : b;
    }
}
