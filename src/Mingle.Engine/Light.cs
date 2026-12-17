using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Length">Steps from the start to the finish; a step is <see cref="LightRace.StepMs"/> of running.</param>
/// <param name="Back">Steps back for who still runs on red.</param>
/// <param name="GraceMs">Time to let go after the light turns red.</param>
/// <param name="Seconds">A race lasts no longer than this.</param>
/// <param name="Twists">The winner of a round decides something about the next one.</param>
/// <param name="ChooseSeconds">How long the winner may think about it.</param>
public sealed record LightSettings(int Rounds = 3, int Length = 25, int Back = 4, int GraceMs = 400, int Seconds = 60, bool Twists = true, int ChooseSeconds = 15);

/// <summary>Fake is yellow: it stops nobody.</summary>
public enum LightKind { Stop, Go, Fake }

/// <param name="At">Milliseconds into the race.</param>
public sealed record LightChange(int At, LightKind Kind);

/// <summary>
/// What the winner of a round picks for the next. For everyone — Fake: yellow lights that mean nothing. Backwards: run on
/// red, stop on green. Heavy: who is caught goes back to the start. On somebody — Weight: one player runs slower.
/// Chain: two are tied, and when one is caught both go back.
/// </summary>
public enum LightTwist { Fake, Backwards, Heavy, Weight, Chain }

/// <param name="Log">When they pressed, let go, pressed again…, in milliseconds of the race.</param>
/// <param name="Start">Where they start; the last round's winner is behind the line.</param>
/// <param name="TiedTo">The other one on the chain.</param>
public sealed record LightRun(string PlayerId, ImmutableArray<int> Log, int Start, bool Slow, string? TiedTo);

/// <summary>Where a player is at some moment.</summary>
/// <param name="CaughtAt">When they were last sent back, by their own hand or by the one they are tied to.</param>
public sealed record LightSpot(string PlayerId, double At, int? FinishedAt, int? CaughtAt, bool Running);

/// <param name="Lights">The whole race's lights: each phone runs the race on its own clock, from the moment this reaches it.</param>
/// <param name="RaceMs">How far the race was when this was sent.</param>
/// <param name="Offer">Between rounds: the twists the winner picks from; everyone sees them, to talk them into one.</param>
/// <param name="Twist">This round's; between rounds, the next one's once it is picked.</param>
public sealed record LightView(ImmutableArray<LightChange> Lights, ImmutableArray<LightRun> Runs, int Length, int Back, int GraceMs, int EndsAt, int RaceMs,
    LightTwist? Twist, ImmutableArray<string> TwistIds, string? ChooserId, ImmutableArray<LightTwist> Twists, int ChooseSeconds) : StandingView
{
    /// <summary>The winner of a round decides something about the next one.</summary>
    public bool HasTwists { get; init; }

    /// <summary>The winner is still choosing.</summary>
    public bool Choosing => ChooserId is not null && Twist is null;
}

/// <summary>
/// Where everyone is at any moment of a race, from the lights and from when each player pressed and let go. The server and
/// every phone count it the same way, so phones send only the presses, timed on their own clock: a slow connection
/// makes nobody late for a light.
/// </summary>
public static class LightRace
{
    public const int StepMs = 800;

    /// <summary>A player with the weight on takes this much longer for a step.</summary>
    private const double Slower = 1.2;

    /// <summary>Still holding after the light turned red, a player brakes: each step takes this much longer.</summary>
    private const double Braking = 3;

    public static ImmutableArray<LightSpot> At(LightView v, int now)
    {
        var runners = v.Runs.Select(r => new Runner(r, v, now)).ToList();
        foreach (var (at, who) in runners.SelectMany(r => r.Caught.Select(at => (at, r))).OrderBy(c => c.at))
        {
            who.RunTo(at);
            if (who.FinishedAt is not null) continue;
            who.GoBack(at);
            if (runners.Find(r => r.Run.PlayerId == who.Run.TiedTo) is not { } tied) continue;
            tied.RunTo(at);
            if (tied.FinishedAt is null) tied.GoBack(at);
        }
        foreach (var r in runners) r.RunTo(now);
        return [.. runners.Select(r => r.Spot)];
    }

    /// <summary>
    /// The race as a phone shows it while presses are still on their way: who was running when the light turned red is
    /// taken to have let go in time, and counts as caught only when nothing else came for <paramref name="late"/> ms.
    /// </summary>
    public static LightView Shown(LightView v, int now, int late) => v with
    {
        Runs = [.. v.Runs.Select(r => r.Log.Length % 2 == 1 && CaughtIn(v, r.Log[^1], now) is { } at && now < at + late ? r with { Log = r.Log.Add(at) } : r)]
    };

    /// <summary>When this press is caught: still held once the time to let go has passed, or made after it.</summary>
    public static int? CaughtIn(LightView v, int from, int to)
    {
        for (var i = 0; i < v.Lights.Length && v.Lights[i].At < to; i++)
        {
            if (v.Lights[i].Kind != LightKind.Stop || i + 1 < v.Lights.Length && v.Lights[i + 1].At <= from) continue;
            var at = Math.Max(from, v.Lights[i].At + (i == 0 ? 0 : v.GraceMs)); // the race starts on red, with nobody running
            if (at < to && (i + 1 == v.Lights.Length || at < v.Lights[i + 1].At)) return at;
        }
        return null;
    }

    /// <summary>When the first red light after this moment starts; earlier than it, if it is on already.</summary>
    private static int RedAfter(LightView v, int from)
    {
        for (var i = 0; i < v.Lights.Length; i++)
            if (v.Lights[i].Kind == LightKind.Stop && (i + 1 == v.Lights.Length || v.Lights[i + 1].At > from)) return v.Lights[i].At;
        return int.MaxValue;
    }

    private sealed class Runner
    {
        private readonly List<(int From, int To, double StepMs)> spans = [];
        private readonly LightView view;
        private readonly bool holding;
        private double at;
        private int clock;
        private int? caughtAt;

        public LightRun Run { get; }
        public List<int> Caught { get; } = [];
        public int? FinishedAt { get; private set; }
        public LightSpot Spot => new(Run.PlayerId, at, FinishedAt, caughtAt, holding && FinishedAt is null);

        public Runner(LightRun run, LightView view, int now)
        {
            (Run, this.view, at) = (run, view, run.Start);
            var stepMs = StepMs * (run.Slow ? Slower : 1);
            for (var i = 0; i < run.Log.Length && run.Log[i] < now; i += 2)
            {
                var to = i + 1 < run.Log.Length ? Math.Min(run.Log[i + 1], now) : now;
                // Caught, they stand until they let go and press again.
                var caught = CaughtIn(view, run.Log[i], to);
                if (caught is { } c) Caught.Add(c);
                var red = RedAfter(view, run.Log[i]);
                spans.Add((run.Log[i], Math.Min(to, red), stepMs));
                spans.Add((Math.Max(run.Log[i], red), caught ?? to, stepMs * Braking));
                holding = caught is null && to == now && now <= red;
            }
        }

        public void RunTo(int until)
        {
            foreach (var (from, to, stepMs) in spans)
            {
                if (FinishedAt is not null) break;
                var (a, b) = (Math.Max(from, clock), Math.Min(to, until));
                if (b <= a) continue;
                var left = (view.Length - at) * stepMs;
                if (b - a >= left) (at, FinishedAt) = (view.Length, a + (int)Math.Ceiling(left));
                else at += (b - a) / stepMs;
            }
            clock = Math.Max(clock, until);
        }

        public void GoBack(int when)
        {
            at = view.Twist == LightTwist.Heavy ? Run.Start : Math.Max(Run.Start, at - view.Back);
            caughtAt = when;
        }
    }
}

/// <summary>
/// «Կարմիր լույս, կանաչ լույս» (Red Light, Green Light): hold a finger on the screen to run, let go on red. The first at
/// the finish wins the round, everyone gets a point for each player behind them, and the winner decides something about
/// the next round, which they start a few steps behind. The lights are random, but the same for everyone.
/// </summary>
public sealed class LightGame : LastStandingGame
{
    /// <summary>The winner of a round starts the next one this many steps behind.</summary>
    public const int WinnerBehind = 3;

    /// <summary>Twists to pick from.</summary>
    private const int Offered = 3;

    /// <summary>How long the race waits for presses that are still on their way: at least and at most.</summary>
    private const int MinLate = 1500, MaxLate = 4000;

    /// <summary>A phone's clock may run a little faster than the server's.</summary>
    private const int ClockSlack = 200;

    /// <summary>More than anyone can press in a race.</summary>
    private const int MaxPresses = 1000;

    private readonly LightSettings settings;
    private readonly Random random;
    private readonly ImmutableArray<int>[] logs;
    private readonly int[] late; // how long each phone's presses take to get here, with its own start of the race
    private ImmutableArray<LightChange> lights = [];
    private ImmutableArray<LightTwist> offer = [];
    private LightTwist? twist, next;
    private ImmutableArray<int> on = [], nextOn = []; // the seats the twist is for
    private int? chooser, behind;
    private int endsAt;
    private DateTimeOffset start, chooseUntil;

    public LightGame(IEnumerable<Player> players, LightSettings settings, IEnumerable<Card>? cards = null, int seed = 0, CardFreshness? fresh = null)
        : base(players, settings.Rounds, cards, seed, fresh)
    {
        this.settings = settings;
        random = new Random(seed);
        logs = new ImmutableArray<int>[Seats];
        late = new int[Seats];
        Lay();
    }

    private IEnumerable<int> Here => Enumerable.Range(0, Seats).Where(s => !IsGone(s));
    private bool Choosing => Stage == StandingStage.Result && chooser is not null && next is null;

    protected override void Lay()
    {
        (twist, on, behind) = (next, nextOn, chooser);
        (next, nextOn, chooser, offer) = (null, [], null, []);
        Array.Fill(logs, []);
        Array.Clear(late);

        var all = ImmutableArray.CreateBuilder<LightChange>();
        all.Add(new(0, LightKind.Stop));
        var at = random.Next(3000, 4500); // time to see who is where
        endsAt = at + settings.Seconds * 1000;
        while (at < endsAt + MaxLate)
        {
            all.Add(new(at, LightKind.Go));
            at += random.Next(1300, 4300);
            if (twist == LightTwist.Fake && random.Next(5) < 3)
            {
                all.Add(new(at, LightKind.Fake));
                at += random.Next(500, 1300);
                if (random.Next(2) == 0)
                {
                    all.Add(new(at, LightKind.Go));
                    at += random.Next(700, 2500);
                }
            }
            all.Add(new(at, LightKind.Stop));
            at += settings.GraceMs + random.Next(600, 2000);
        }
        lights = all.ToImmutable();
    }

    protected override void FirstTurn(DateTimeOffset now)
    {
        start = now;
        NextTurn(now, (int)Math.Ceiling(endsAt / 1000.0));
    }

    protected override IEnumerable<int> Options(int seat) => [];

    /// <summary>My presses so far: the whole list each time, so one lost on the way comes with the next.</summary>
    /// <param name="turn">The race the phone was showing; presses for one that is over are dropped.</param>
    /// <returns>Whether they were taken.</returns>
    public bool Run(string playerId, int turn, ImmutableArray<int> log, DateTimeOffset now)
    {
        var seat = Seat(playerId);
        if (Stage != StandingStage.Playing || turn != Turn) return false;
        var ms = RaceMs(now);
        var known = logs[seat];
        if (log.IsDefault || log.Length > MaxPresses || log.Length < known.Length || !log.Take(known.Length).SequenceEqual(known)) return false; // an older list than the one here
        // A phone's race starts later than the server's, never earlier. Bots send the whole race at once.
        if (log.Zip(log.Skip(1)).Any(p => p.First > p.Second) || log.Any(t => t < 0 || !IsBot(seat) && t > ms + ClockSlack)) throw new StandingRuleException("Not a press of this race.");
        logs[seat] = log;
        if (!IsBot(seat) && log.Length > known.Length) late[seat] = Math.Max(0, ms - log[^1]);
        return true;
    }

    public override void TimeUp(DateTimeOffset now)
    {
        if (Stage == StandingStage.Playing) SettleWhenPicked(now);
        // Out of time: anything on offer, on anyone.
        else if (Choosing && now >= chooseUntil.AddSeconds(-1)) ChooseAny();
    }

    /// <summary>The race is over when at most one player is still running, or no person is, or its time is up.</summary>
    protected override void SettleWhenPicked(DateTimeOffset now)
    {
        var at = SeenMs(now);
        var running = LightRace.At(Race(now), at).Where(s => s.FinishedAt is null).Select(s => Seat(s.PlayerId)).ToList();
        if (at < endsAt && running.Count > 1 && running.Any(s => !IsBot(s))) return;
        Settle(now);
    }

    protected override void Settle(DateTimeOffset now)
    {
        var spots = LightRace.At(Race(now), Math.Min(SeenMs(now), endsAt));
        // By the time at the finish; those who did not get there, by how far they got.
        (int, double) Order(LightSpot s) => s.FinishedAt is { } f ? (1, -f) : (0, s.At);
        var best = spots.Max(Order);
        foreach (var s in spots) Place(Seat(s.PlayerId), Order(s) == best ? null : 1 + spots.Count(x => Order(x).CompareTo(Order(s)) < 0));
        for (var i = 0; i < Seats; i++) if (IsGone(i)) Place(i, 0);
        FinishRound(now);
    }

    /// <summary>The points are on the screen, and the winner decides about the next round.</summary>
    protected override void ShowResult(DateTimeOffset now)
    {
        base.ShowResult(now);
        if (!settings.Twists || LastRound) return;
        // Level at the top, so nobody ran: the one with fewer points, then by turns.
        chooser = Here.Where(IsIn).OrderBy(PointsOf).ThenBy(s => (s + Round) % Seats).Cast<int?>().FirstOrDefault();
        offer = [.. Enum.GetValues<LightTwist>().Where(t => t != twist && (t != LightTwist.Chain || Here.Count() > 2)).OrderBy(_ => random.Next()).Take(Offered).Order()];
        chooseUntil = now.AddSeconds(settings.ChooseSeconds);
    }

    /// <summary>How many players a twist is put on; 0 is for everyone.</summary>
    public static int Targets(LightTwist twist) => twist switch { LightTwist.Weight => 1, LightTwist.Chain => 2, _ => 0 };

    /// <summary>The winner's pick. Never on themselves: it would only ever be to look fair.</summary>
    public void Choose(string playerId, LightTwist pick, ImmutableArray<string> targets)
    {
        if (!Choosing || Seat(playerId) != chooser) throw new StandingRuleException("Not yours to choose.");
        var seats = (targets.IsDefault ? [] : targets).Select(Seat).Distinct().ToImmutableArray();
        if (!offer.Contains(pick) || seats.Length != Targets(pick) || seats.Any(s => s == chooser || IsGone(s))) throw new StandingRuleException("Not that one.");
        (next, nextOn) = (pick, seats);
    }

    private void ChooseAny()
    {
        var others = Here.Where(s => s != chooser).OrderBy(_ => random.Next()).ToList();
        var can = offer.Where(t => Targets(t) <= others.Count).ToList();
        next = can[random.Next(can.Count)];
        nextOn = [.. others.Take(Targets(next.Value))];
    }

    public override void Next(DateTimeOffset now)
    {
        if (Choosing) throw new StandingRuleException("The winner is still choosing.");
        base.Next(now);
    }

    public override void Leave(string playerId, DateTimeOffset now)
    {
        base.Leave(playerId, now);
        if (Choosing && IsGone(chooser!.Value)) ChooseAny();
    }

    private int RaceMs(DateTimeOffset now) => Stage == StandingStage.Playing ? (int)Math.Clamp((now - start).TotalMilliseconds, 0, int.MaxValue / 2) : 0;

    /// <summary>The moment of the race by which everyone's presses have surely arrived.</summary>
    private int SeenMs(DateTimeOffset now) => Math.Max(0, RaceMs(now) - Math.Clamp(Here.Max(s => late[s]) + 500, MinLate, MaxLate));

    private LightView Race(DateTimeOffset now)
    {
        var racing = Stage == StandingStage.Playing;
        var (shown, onSeats) = racing ? (twist, on) : (next, nextOn);
        string? TiedTo(int seat) => racing && twist == LightTwist.Chain && on.Contains(seat) && on.First(s => s != seat) is var other && !IsGone(other) ? PlayerId(other) : null;
        return new(racing ? lights : [],
            racing ? ForEachHere((p, i) => new LightRun(p, logs[i], i == behind ? -WinnerBehind : 0, twist == LightTwist.Weight && on.Contains(i), TiedTo(i))) : [],
            settings.Length, settings.Back, settings.GraceMs, endsAt, RaceMs(now),
            shown, [.. onSeats.Where(s => !IsGone(s)).Select(PlayerId)], Stage == StandingStage.Result && chooser is { } c ? PlayerId(c) : null, offer,
            Choosing ? Math.Max(0, (int)Math.Ceiling((chooseUntil - now).TotalSeconds)) : 0)
        {
            HasTwists = settings.Twists,
        };
    }

    public LightView ForPlayer(string playerId, Lang lang, DateTimeOffset now) => Fill(Race(now), playerId, lang, now);
}
