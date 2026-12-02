using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>How a blitz game is played: one player at a time, or the phone passed around until the bomb goes off.</summary>
public enum BlitzStyle
{
    /// <summary>Each player in turn answers as many cards as they can in a minute.</summary>
    Sprint,
    /// <summary>One card a round; the phone is passed after each answer; a hidden timer explodes on whoever holds it.</summary>
    Bomb,
    /// <summary>Like the bomb, but everyone has their own seconds that only run while they hold the phone.</summary>
    Clock,
}

/// <summary>
/// The bomb ways of playing blitz, on one phone. Everyone has one life: whoever holds the phone when the bomb goes
/// off (or whose own clock runs out) is out, and the last one standing wins. The clock lives in the client; this
/// class keeps who holds the phone, who is out, and each player's seconds.
/// </summary>
public sealed class BombGame
{
    /// <summary>Hidden bomb: a round lasts a random time in this range, never shown.</summary>
    public const int MinFuseSeconds = 20, MaxFuseSeconds = 60;
    /// <summary>Own clock: each player's seconds at the start of every round.</summary>
    public const double ClockSeconds = 30;

    private readonly List<Player> alive;
    private readonly List<Player> out_ = [];
    private readonly Dictionary<string, double> clocks = [];

    public BombGame(ImmutableArray<Player> players, BlitzStyle style)
    {
        if (players.Length < 2) throw new ArgumentException("At least 2 players are needed.", nameof(players));
        if (style == BlitzStyle.Sprint) throw new ArgumentException("Sprint is not a bomb game.", nameof(style));
        Players = players;
        Style = style;
        alive = [.. players];
        StartRound(players[0]);
    }

    public ImmutableArray<Player> Players { get; }
    public BlitzStyle Style { get; }
    public Player Holder { get; private set; } = null!;
    public int Round { get; private set; }
    public ImmutableArray<Player> Alive => [.. alive];
    public Player? Winner => alive.Count == 1 ? alive[0] : null;
    public bool Over => Winner is not null;

    /// <summary>Who will get the phone next.</summary>
    public Player NextHolder => alive[(alive.IndexOf(Holder) + 1) % alive.Count];

    /// <summary>Own clock: a player's seconds left this round.</summary>
    public double SecondsLeft(Player player) => clocks.TryGetValue(player.Id, out var s) ? s : 0;

    /// <summary>The holder said an answer the others accepted: the phone goes to the next player still in.</summary>
    public void Pass()
    {
        if (Over) throw new InvalidOperationException("The game is over.");
        Holder = NextHolder;
    }

    /// <summary>Own clock: time passed while the holder had the phone. Returns the player who ran out, if any.</summary>
    public Player? Spend(double seconds)
    {
        if (Over || Style != BlitzStyle.Clock) return null;
        clocks[Holder.Id] = Math.Max(0, SecondsLeft(Holder) - seconds);
        return clocks[Holder.Id] <= 0 ? Explode() : null;
    }

    /// <summary>The bomb goes off on the holder: they are out, and the next round starts with the player after them.</summary>
    public Player Explode()
    {
        if (Over) throw new InvalidOperationException("The game is over.");
        var loser = Holder;
        var next = NextHolder;
        alive.Remove(loser);
        out_.Add(loser);
        if (!Over) StartRound(next);
        return loser;
    }

    /// <summary>Final places: the winner first, then everyone in reverse order of going out.</summary>
    public ImmutableArray<Player> Places => [.. alive, .. Enumerable.Reverse(out_)];

    private void StartRound(Player first)
    {
        Round++;
        Holder = first;
        foreach (var p in alive) clocks[p.Id] = ClockSeconds;
    }
}
