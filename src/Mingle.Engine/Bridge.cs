using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="FirstRows">Length of a round's first bridge.</param>
/// <param name="ShowSeconds">How long the safe path is lit before everyone has to remember it.</param>
/// <param name="StepSeconds">Time to pick a tile for each step.</param>
public sealed record BridgeSettings(int Rounds = 3, int ShowSeconds = 4, int StepSeconds = 6, int FirstRows = 10);

/// <summary>Showing: the path is lit. Crossing: step by step from memory. Across: who is left made it, a longer bridge is next.</summary>
public enum BridgePhase { Showing, Crossing, Across }

/// <summary>A player on the bridge; <paramref name="Tile"/> is null before the first step.</summary>
public sealed record BridgePiece(string PlayerId, int? Tile, bool Out);

/// <param name="Bridge">Which bridge of this round, from 1; each is longer than the one before.</param>
/// <param name="Rows">The bridge's length; row 0 is the first step, and tile ids go row by row.</param>
/// <param name="Row">The row everyone steps on next.</param>
/// <param name="Path">The safe column of each row, or −1 where this player must remember it.</param>
/// <param name="Broken">Tiles someone fell through.</param>
public sealed record BridgeView(BridgePhase Phase, int Bridge, int Columns, int Rows, int Row, ImmutableArray<int> Path, ImmutableArray<int> Broken, ImmutableArray<BridgePiece> Pieces) : StandingView;

/// <summary>
/// «Ապակե կամուրջ» (Glass Bridge): one tile in each row holds. The safe path is lit for a few seconds, then everyone
/// steps row by row from memory, all at once; a wrong tile breaks, and who doesn't pick in time falls too. Players who
/// are out see the path again, to help the others out loud, or lie to them. Who crosses goes on to a longer bridge,
/// until one is left. The path is random, but the same for everyone and shown to everyone.
/// </summary>
public sealed class BridgeGame : LastStandingGame
{
    public const int Columns = 5;

    /// <summary>After this many bridges whoever still stands shares the round, so it always ends.</summary>
    public const int MaxBridges = 6;

    /// <summary>More time to find the new bridge, and to see the last step happen; and how long "you made it" stays.</summary>
    private const int ShowMore = 1, StepMore = 1, AcrossSeconds = 3;

    private readonly BridgeSettings settings;
    private readonly Random random;
    private readonly int?[] at;
    private readonly HashSet<int> broken = [];
    private int[] path = [];
    private int bridge, row;
    private BridgePhase phase;

    public BridgeGame(IEnumerable<Player> players, BridgeSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Rounds, cards, seed, fresh)
    {
        this.settings = settings;
        random = new Random(seed);
        at = new int?[Seats];
        Lay();
    }

    /// <summary>The longest bridge that still fits a small phone.</summary>
    public const int MaxRows = 15;

    /// <summary>Each bridge is a row longer than the one before, and shown for the same time.</summary>
    private int Length => Math.Min(settings.FirstRows + bridge - 1, MaxRows);

    /// <summary>The tile that holds in the row everyone steps on next. For bots, whose memory is the server's.</summary>
    public int SafeTile => row * Columns + path[row];

    protected override void Lay()
    {
        bridge = 0;
        Build();
    }

    private void Build()
    {
        bridge++;
        row = 0;
        phase = BridgePhase.Showing;
        path = [.. Enumerable.Range(0, Length).Select(_ => random.Next(Columns))];
        Array.Clear(at);
        broken.Clear();
    }

    protected override void FirstTurn(DateTimeOffset now) => NextTurn(now, settings.ShowSeconds + ShowMore);

    protected override IEnumerable<int> Options(int seat) =>
        phase == BridgePhase.Crossing && IsIn(seat) ? Enumerable.Range(row * Columns, Columns) : [];

    protected override void SettleWhenPicked(DateTimeOffset now)
    {
        if (phase == BridgePhase.Crossing) base.SettleWhenPicked(now);
    }

    protected override void Settle(DateTimeOffset now)
    {
        switch (phase)
        {
            case BridgePhase.Showing:
                phase = BridgePhase.Crossing;
                NextTurn(now, settings.StepSeconds);
                return;
            case BridgePhase.Across:
                Build();
                FirstTurn(now);
                return;
        }
        foreach (var seat in In.ToList())
        {
            if (Picks.TryGetValue(seat, out var tile)) at[seat] = tile;
            if (at[seat] == SafeTile) continue;
            if (Picks.ContainsKey(seat)) broken.Add(tile);
            Fall(seat);
        }
        row++;
        if (In.Count() <= 1 || row == path.Length && bridge == MaxBridges) FinishRound(now);
        else if (row < path.Length) NextTurn(now, settings.StepSeconds + StepMore);
        else
        {
            phase = BridgePhase.Across;
            NextTurn(now, AcrossSeconds);
        }
    }

    public BridgeView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        // Those still crossing see only the rows behind them.
        var remember = Stage == StandingStage.Playing && phase == BridgePhase.Crossing && (SeatOrWatcher(playerId) is var seat and >= 0 ? IsIn(seat) : true);
        return Fill(new BridgeView(phase, bridge, Columns, path.Length, row, [.. path.Select((c, r) => remember && r >= row ? -1 : c)], [.. broken],
            ForEachHere((p, i) => new BridgePiece(p, at[i], !IsIn(i)))), playerId, lang, now);
    }
}
