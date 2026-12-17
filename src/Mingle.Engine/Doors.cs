using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="TalkSeconds">To say which door you take, true or not.</param>
/// <param name="ChooseSeconds">To choose a door in secret, or to set the trap; the last two walk with both times together.</param>
/// <param name="Star">Each time one door has a star: a point for getting through it.</param>
/// <param name="Word">A point for getting through the door you said.</param>
public sealed record DoorsSettings(int Rounds = 3, int TalkSeconds = 10, int ChooseSeconds = 8, bool Star = true, bool Word = true);

/// <summary>
/// Talking: everyone says a door. Choosing: everyone takes one in secret. Trapping and Walking: the last two, one sets a
/// trap and the other walks. Open: the doors are open and everyone sees who lied.
/// </summary>
public enum DoorsPhase { Talking, Choosing, Trapping, Walking, Open }

/// <param name="Said">The door they said, for everyone to see; from the one who set the trap, the door they call safe.</param>
/// <param name="Door">The door they took, once the doors are open.</param>
/// <param name="Fell">They fell just now.</param>
/// <param name="Bonus">Points they got just now, for the star and for keeping their word.</param>
public sealed record DoorsPiece(string PlayerId, int? Said, int? Door, bool Out, bool Fell, int Bonus);

/// <param name="Broken">The doors nobody gets through: once open, and before that the trap, only for the one who set it.</param>
public sealed record DoorsView(DoorsPhase Phase, int Doors, string? TrapperId, string? WalkerId, int? Star, bool WordCounts, ImmutableArray<int> Broken, ImmutableArray<DoorsPiece> Pieces) : StandingView;

/// <summary>
/// «Երեք դուռ» (Three Doors): everyone says which door they take, true or not, then takes one in secret. The floor
/// behind the fullest door breaks under them; when that would be everyone, nobody falls. Who is left when a floor broke
/// gets a point for the door with the star, which is why everyone wants it, and one for going where they said. The last two play a duel: one
/// sets a trap behind a door and says which is safe, the other walks through one, then they change places.
/// </summary>
public sealed class DoorsGame : LastStandingGame
{
    public const int Doors = 3;

    /// <summary>After this many openings whoever still stands shares the round, so it always ends.</summary>
    public const int MaxOpenings = 15;

    private const int OpenSeconds = 4;

    private readonly DoorsSettings settings;
    private readonly Random random;
    private readonly int?[] said, took;
    private readonly int[] bonus;
    private readonly HashSet<int> broken = [];
    private readonly HashSet<int> fell = [];
    private int? trapper;
    private int openings;
    private int? star;
    private DoorsPhase phase;

    public DoorsGame(IEnumerable<Player> players, DoorsSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Rounds, cards, seed, fresh)
    {
        this.settings = settings;
        random = new Random(seed);
        (said, took, bonus) = (new int?[Seats], new int?[Seats], new int[Seats]);
        Shine(); // the rules speak of it before the first turn
    }

    private bool Duel => phase is DoorsPhase.Trapping or DoorsPhase.Walking;
    private int? Walker => trapper is { } t ? In.Where(s => s != t).Cast<int?>().FirstOrDefault() : null;

    protected override void Lay()
    {
        (trapper, openings) = (null, 0);
        Close();
    }

    private void Shine() => star = settings.Star ? random.Next(Doors) : null;

    private void Close()
    {
        Array.Clear(said);
        Array.Clear(took);
        Array.Clear(bonus);
        broken.Clear();
        fell.Clear();
    }

    protected override void FirstTurn(DateTimeOffset now)
    {
        Close();
        if (Turn > 0) Shine();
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
                else if (w == star) bonus[walker]++;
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
                // Only when a floor broke: all together through one door must not be a way to collect points.
                foreach (var seat in In) bonus[seat] = (took[seat] == star ? 1 : 0) + (settings.Word && took[seat] == said[seat] ? 1 : 0);
                break;
        }
        phase = DoorsPhase.Open;
        openings++;
        for (var i = 0; i < Seats; i++) Give(i, bonus[i]);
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
            star, settings.Word,
            open || Duel && me == trapper ? [.. broken] : [],
            ForEachHere((p, i) => new DoorsPiece(p, Says(i), open ? took[i] : null, !IsIn(i), fell.Contains(i), bonus[i]))), playerId, lang, now);
    }
}
