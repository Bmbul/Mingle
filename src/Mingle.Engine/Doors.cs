using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="TalkSeconds">To say which door you take, true or not.</param>
/// <param name="ChooseSeconds">To choose a door in secret, or to set the trap; the last two walk with both times together.</param>
public sealed record DoorsSettings(int Rounds = 3, int TalkSeconds = 10, int ChooseSeconds = 8);

/// <summary>
/// Talking: everyone says a door. Choosing: everyone takes one in secret. Trapping and Walking: the last two, one sets a
/// trap and the other walks. Open: the doors are open and everyone sees who lied.
/// </summary>
public enum DoorsPhase { Talking, Choosing, Trapping, Walking, Open }

/// <param name="Said">The door they said, for everyone to see; from the one who set the trap, the door they call safe.</param>
/// <param name="Door">The door they took, once the doors are open.</param>
/// <param name="Fell">They fell just now.</param>
public sealed record DoorsPiece(string PlayerId, int? Said, int? Door, bool Out, bool Fell);

/// <param name="Broken">The doors nobody gets through: once open, and before that the trap, only for the one who set it.</param>
public sealed record DoorsView(DoorsPhase Phase, int Doors, string? TrapperId, string? WalkerId, ImmutableArray<int> Broken, ImmutableArray<DoorsPiece> Pieces) : StandingView;

/// <summary>
/// «Երեք դուռ» (Three Doors): everyone says which door they take, true or not, then takes one in secret. The floor
/// behind the fullest door breaks under them; when that would be everyone, nobody falls. The last two play a duel: one
/// sets a trap behind a door and says which is safe, the other walks through one, then they change places.
/// </summary>
public sealed class DoorsGame : LastStandingGame
{
    public const int Doors = 3;

    /// <summary>After this many openings whoever still stands shares the round, so it always ends.</summary>
    public const int MaxOpenings = 15;

    private const int OpenSeconds = 4;

    private readonly DoorsSettings settings;
    private readonly int?[] said, took;
    private readonly HashSet<int> broken = [];
    private readonly HashSet<int> fell = [];
    private int? trapper;
    private int openings;
    private DoorsPhase phase;

    public DoorsGame(IEnumerable<Player> players, DoorsSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Rounds, cards, seed, fresh)
    {
        this.settings = settings;
        (said, took) = (new int?[Seats], new int?[Seats]);
    }

    private bool Duel => phase is DoorsPhase.Trapping or DoorsPhase.Walking;
    private int? Walker => trapper is { } t ? In.Where(s => s != t).Cast<int?>().FirstOrDefault() : null;

    protected override void Lay()
    {
        (trapper, openings) = (null, 0);
        Close();
    }

    private void Close()
    {
        Array.Clear(said);
        Array.Clear(took);
        broken.Clear();
        fell.Clear();
    }

    protected override void FirstTurn(DateTimeOffset now)
    {
        Close();
        if (In.Count() > 2)
        {
            phase = DoorsPhase.Talking;
            NextTurn(now, settings.TalkSeconds);
            return;
        }
        // Setting the trap first is the better place, so it goes to whoever is behind, and by turns when they are level.
        trapper ??= In.OrderBy(PointsOf).ThenBy(s => (s + Round) % Seats).First();
        phase = DoorsPhase.Trapping;
        NextTurn(now, settings.ChooseSeconds);
    }

    protected override IEnumerable<int> Options(int seat) =>
        IsIn(seat) && (phase is DoorsPhase.Talking or DoorsPhase.Choosing or DoorsPhase.Walking || phase == DoorsPhase.Trapping && seat == trapper)
            ? Enumerable.Range(0, Doors) : [];

    protected override void SettleWhenPicked(DateTimeOffset now)
    {
        if (phase == DoorsPhase.Open) return;
        // In the duel only one of the two is waited for; with the other gone there is nothing to wait for.
        if (Duel ? In.Any(IsGone) || Picks.ContainsKey((phase == DoorsPhase.Trapping ? trapper : Walker)!.Value) : In.All(s => Picks.ContainsKey(s) || IsGone(s))) Settle(now);
    }

    protected override void Settle(DateTimeOffset now)
    {
        var duel = Duel;
        foreach (var seat in In.Where(IsGone).ToList()) Fall(seat);
        if (In.Count() <= 1) { FinishRound(now); return; }
        switch (phase)
        {
            case DoorsPhase.Open:
                if (openings >= MaxOpenings) FinishRound(now);
                else FirstTurn(now);
                return;
            case DoorsPhase.Talking when In.Count() == 2: // the others left
                FirstTurn(now);
                return;
            case DoorsPhase.Talking:
                foreach (var (seat, door) in Picks) said[seat] = door;
                phase = DoorsPhase.Choosing;
                NextTurn(now, settings.ChooseSeconds);
                return;
            case DoorsPhase.Trapping when Picks.TryGetValue(trapper!.Value, out var trap):
                broken.Add(trap);
                phase = DoorsPhase.Walking;
                NextTurn(now, settings.TalkSeconds + settings.ChooseSeconds);
                return;
            case DoorsPhase.Trapping:
                Drop(trapper!.Value);
                break;
            case DoorsPhase.Walking:
                var walker = Walker!.Value;
                if (Picks.TryGetValue(trapper!.Value, out var word)) said[trapper.Value] = word;
                if (Picks.TryGetValue(walker, out var way)) took[walker] = way;
                if (took[walker] is not { } w || broken.Contains(w)) Drop(walker);
                break;
            case DoorsPhase.Choosing:
                foreach (var seat in In.ToList())
                {
                    if (Picks.TryGetValue(seat, out var door)) took[seat] = door;
                    else Drop(seat);
                }
                var full = In.GroupBy(s => took[s]!.Value).ToList();
                var most = full.Select(g => g.Count()).DefaultIfEmpty().Max();
                if (full.All(g => g.Count() == most)) break; // it would be everyone
                foreach (var g in full.Where(g => g.Count() == most).ToList())
                {
                    broken.Add(g.Key);
                    foreach (var seat in g.ToList()) Drop(seat);
                }
                break;
        }
        phase = DoorsPhase.Open;
        openings++;
        if (In.Count() <= 1) { FinishRound(now); return; }
        if (duel) trapper = Walker;
        NextTurn(now, OpenSeconds);
    }

    private void Drop(int seat)
    {
        Fall(seat);
        fell.Add(seat);
    }

    public DoorsView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var open = phase == DoorsPhase.Open;
        // What is being said is seen as it is said; what is being chosen is not.
        int? Says(int seat) => phase == DoorsPhase.Talking || phase == DoorsPhase.Walking && seat == trapper
            ? Picks.TryGetValue(seat, out var door) ? door : null : said[seat];
        var me = SeatOrWatcher(playerId);
        return Fill(new DoorsView(phase, Doors, Duel ? PlayerId(trapper!.Value) : null, Duel && Walker is { } w ? PlayerId(w) : null,
            open || Duel && me == trapper ? [.. broken] : [],
            ForEachHere((p, i) => new DoorsPiece(p, Says(i), open ? took[i] : null, !IsIn(i), fell.Contains(i)))), playerId, lang, now);
    }
}
