using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>
/// Ready: everyone reads the rules. Playing: turns, until one player is left. Asking: that player picks a question and
/// who answers it out loud. Result: the round is over, with the points. Ended: final scores.
/// </summary>
public enum StandingStage { Ready, Playing, Asking, Result, Ended }

/// <summary>A question, in the viewer's language; <paramref name="Options"/> only for "would you rather".</summary>
public sealed record StandingQuestion(string Text, ImmutableArray<string> Options);

public sealed record StandingScore(string PlayerId, int Points, int Round);

/// <summary>What every game of <see cref="LastStandingGame"/> shows; each adds its board.</summary>
public abstract record StandingView
{
    public StandingStage Stage { get; init; }
    public int Round { get; init; }
    public int Rounds { get; init; }
    /// <summary>Counts up through the whole game, so a tap that arrives late is not taken for the next turn's.</summary>
    public int Turn { get; init; }
    public int SecondsLeft { get; init; }
    /// <summary>The tiles I can tap.</summary>
    public ImmutableArray<int> Options { get; init; } = [];
    /// <summary>The tile I tapped this turn; still mine to change until everyone has.</summary>
    public int? MyPick { get; init; }
    /// <summary>Who is still in the room, and who of them is out of this round.</summary>
    public ImmutableArray<string> PlayerIds { get; init; } = [];
    public ImmutableArray<string> OutIds { get; init; } = [];
    /// <summary>Who has read the rules, before the first turn.</summary>
    public ImmutableArray<string> ReadIds { get; init; } = [];
    /// <summary>Whether the last one standing asks a question after each round.</summary>
    public bool Talk { get; init; }
    /// <summary>Who asks, from the end of a round until the next one; when everyone fell, one of those who fell last.</summary>
    public string? AskerId { get; init; }
    /// <summary>The questions to pick from, only for the one who asks.</summary>
    public ImmutableArray<StandingQuestion> Offer { get; init; } = [];
    /// <summary>The question that was asked, to <see cref="TargetId"/>.</summary>
    public StandingQuestion? Question { get; init; }
    public string? TargetId { get; init; }
    /// <summary>Best first; <see cref="StandingScore.Round"/> is what the last round gave.</summary>
    public ImmutableArray<StandingScore> Scores { get; init; } = [];
    public ImmutableArray<string> Winners { get; init; } = [];
}

public sealed class StandingRuleException(string message) : Exception(message);

/// <summary>
/// A game of rounds where players drop out until one is left («Փլվող հատակ», «Ապակե կամուրջ»; «Կարմիր լույս» is a race, see <see cref="LightGame"/>): in each turn everyone
/// picks a tile at once, against the clock. A round gives a point for every player you outlasted, and the last one
/// standing asks someone a question, answered out loud or skipped for a point to the one who asked. The games add the
/// board and what a turn does on it. Not thread-safe: a room calls it under its lock.
/// </summary>
public abstract class LastStandingGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 10;

    /// <summary>The questions one person can be asked out loud: not votes and not numbers.</summary>
    public static readonly ImmutableArray<CardKind> Askable = [CardKinds.OpenQuestion, CardKinds.FinishSentence, CardKinds.WouldYouRather];

    /// <summary>Questions the last one standing picks from.</summary>
    private const int Offered = 3;

    private readonly ImmutableArray<string> players;
    private readonly ImmutableArray<bool> bots; // by seat
    private readonly int rounds;
    private readonly int?[] outAt; // the turn each seat fell
    private readonly int[] points, roundPoints;
    private readonly int[] asks; // questions each seat has asked
    private readonly HashSet<int> gone = []; // left the room
    private readonly List<Card> questions; // the next ones first
    private readonly List<string> asked = [];
    private readonly bool talk;
    private int? asker, target;
    private Card? question;
    private DateTimeOffset deadline;

    /// <summary>Seat → tile, of those still in.</summary>
    protected Dictionary<int, int> Picks { get; } = [];
    private readonly HashSet<int> read = [];
    protected int Seats => players.Length;

    public StandingStage Stage { get; private set; } = StandingStage.Ready;
    public int Round { get; private set; } = 1;
    public int Turn { get; private set; }
    public IEnumerable<string> PlayedCardIds => asked;

    /// <param name="cards">Questions for the last one standing; with none everyone can read, or only one person among bots, there is no asking.</param>
    protected LastStandingGame(IEnumerable<Player> players, int rounds, IEnumerable<Card>? cards, int seed, CardFreshness? fresh)
    {
        var all = players.ToList();
        if (all.Count is < MinPlayers or > MaxPlayers) throw new StandingRuleException($"{MinPlayers} to {MaxPlayers} players.");
        if (rounds is < 1 or > 10) throw new StandingRuleException("1 to 10 rounds.");
        this.players = [.. all.Select(p => p.Id)];
        bots = [.. all.Select(p => p.Bot)];
        this.rounds = rounds;
        questions = [.. (cards ?? []).Where(c => Askable.Contains(c.Kind) && all.All(p => c.Supports(p.Lang))).DistinctBy(c => c.Id).Freshest(fresh, new Random(seed))];
        talk = questions.Count > 0 && People.Count() > 1;
        outAt = new int?[all.Count];
        (points, roundPoints, asks) = (new int[all.Count], new int[all.Count], new int[all.Count]);
    }

    /// <summary>A new board, with everyone on it.</summary>
    protected abstract void Lay();

    protected abstract void FirstTurn(DateTimeOffset now);

    /// <summary>Everyone has picked, or time is up.</summary>
    protected abstract void Settle(DateTimeOffset now);

    protected abstract IEnumerable<int> Options(int seat);

    /// <summary>The seats still standing.</summary>
    protected IEnumerable<int> In => Enumerable.Range(0, Seats).Where(IsIn);
    /// <summary>The seats that can ask and answer out loud.</summary>
    private IEnumerable<int> People => Enumerable.Range(0, players.Length).Where(i => !bots[i] && !gone.Contains(i));
    protected bool IsIn(int seat) => outAt[seat] is null;
    protected bool IsGone(int seat) => gone.Contains(seat);
    protected bool IsBot(int seat) => bots[seat];
    protected bool LastRound => Round >= rounds;
    protected string PlayerId(int seat) => players[seat];
    protected int PointsOf(int seat) => points[seat];
    protected int RoundPointsOf(int seat) => roundPoints[seat];

    /// <summary>How many points each player behind you gives in this round.</summary>
    protected virtual int Worth => 1;

    /// <summary>Everyone has read the rules: the first turn.</summary>
    public void Begin(DateTimeOffset now)
    {
        if (Stage != StandingStage.Ready) throw new StandingRuleException("It has already started.");
        FirstTurn(now);
    }

    /// <summary>I have read the rules; the game begins once every person has (bots need not).</summary>
    public void Read(string playerId, DateTimeOffset now)
    {
        if (Stage != StandingStage.Ready) return;
        read.Add(Seat(playerId));
        BeginWhenRead(now);
    }

    private void BeginWhenRead(DateTimeOffset now)
    {
        if (People.All(read.Contains)) Begin(now);
    }

    /// <summary>The tile I tap. Can be changed until the turn ends.</summary>
    /// <param name="turn">The turn the player was looking at; a tap for a turn that is over is dropped.</param>
    public void Pick(string playerId, int turn, int tile, DateTimeOffset now)
    {
        var seat = Seat(playerId);
        if (Stage != StandingStage.Playing || turn != Turn) return;
        if (!Options(seat).Contains(tile)) throw new StandingRuleException("Not that tile.");
        if (!IsIn(seat)) { PickOut(seat, tile); return; }
        Picks[seat] = tile;
        SettleWhenPicked(now);
    }

    /// <summary>A tap of someone who is out; their <see cref="Options"/> say whether they may.</summary>
    protected virtual void PickOut(int seat, int tile) { }

    /// <summary>The tile someone who is out has tapped.</summary>
    protected virtual int? OutPick(int seat) => null;

    public virtual void TimeUp(DateTimeOffset now)
    {
        if (Stage != StandingStage.Playing || now < deadline.AddSeconds(-1)) return;
        Settle(now);
    }

    /// <summary>The last one standing (or one of the last to fall) asks: one of the offered questions, and who answers it.</summary>
    public void Ask(string playerId, int offered, string targetId)
    {
        if (Stage != StandingStage.Asking || question is not null || Seat(playerId) != asker) throw new StandingRuleException("Not your question to ask.");
        var to = Seat(targetId);
        if (to == asker || !People.Contains(to)) throw new StandingRuleException("Ask someone else.");
        if (offered < 0 || offered >= Offer.Count()) throw new StandingRuleException("No such question.");
        (target, question) = (to, questions[offered]);
        // The ones not asked come back after all the others.
        var passed = Offer.Where(c => c != question).ToList();
        questions.RemoveRange(0, passed.Count + 1);
        questions.AddRange(passed);
        asked.Add(question.Id);
        asks[asker!.Value]++;
    }

    /// <summary>The question was answered out loud, says either of the two; or the one who was asked skips it, for a point to the other.</summary>
    public void Answered(string playerId, bool skip, DateTimeOffset now)
    {
        var seat = Seat(playerId);
        if (Stage != StandingStage.Asking || question is null || seat != target && (skip || seat != asker)) throw new StandingRuleException("Not your question.");
        if (skip)
        {
            points[asker!.Value]++;
            roundPoints[asker.Value]++;
        }
        ShowResult(now);
    }

    /// <summary>On without the question: whoever should ask or answer is not there.</summary>
    public void DropQuestion(DateTimeOffset now)
    {
        if (Stage == StandingStage.Asking) ShowResult(now);
    }

    protected virtual void ShowResult(DateTimeOffset now) => Stage = StandingStage.Result;

    private IEnumerable<Card> Offer => questions.Take(Offered);

    /// <summary>Everyone has seen the points: a new round, or the end after the last.</summary>
    public virtual void Next(DateTimeOffset now)
    {
        if (Stage != StandingStage.Result) throw new StandingRuleException("Not the time for that.");
        if (LastRound) { Stage = StandingStage.Ended; return; }
        Round++;
        for (var i = 0; i < Seats; i++) outAt[i] = gone.Contains(i) ? 0 : null;
        Array.Clear(roundPoints);
        (asker, target, question) = (null, null, null);
        Lay();
        FirstTurn(now);
    }

    /// <summary>A player left for good: they fall, and the next rounds start without them. One player alone ends the game.</summary>
    public virtual void Leave(string playerId, DateTimeOffset now)
    {
        if (Stage == StandingStage.Ended || players.IndexOf(playerId) is not (var seat and >= 0)) return;
        gone.Add(seat);
        Picks.Remove(seat);
        if (Seats - gone.Count < MinPlayers) Stage = StandingStage.Ended;
        else if (Stage == StandingStage.Playing) SettleWhenPicked(now);
        else if (Stage == StandingStage.Ready) { outAt[seat] = 0; BeginWhenRead(now); }
        else if (seat == asker || seat == target || People.Count() < 2) DropQuestion(now);
    }

    public void End() => Stage = StandingStage.Ended;

    /// <summary>The most points; nobody when everyone is level.</summary>
    public ImmutableArray<string> Winners => points.Min() == points.Max() ? [] : [.. players.Where((_, i) => points[i] == points.Max())];

    protected void NextTurn(DateTimeOffset now, int seconds)
    {
        Turn++;
        Picks.Clear();
        deadline = now.AddSeconds(seconds);
        Stage = StandingStage.Playing;
    }

    /// <summary>When everyone who should has picked, the turn need not wait for the clock.</summary>
    protected virtual void SettleWhenPicked(DateTimeOffset now)
    {
        if (In.All(s => Picks.ContainsKey(s) || gone.Contains(s))) Settle(now);
    }

    protected void Fall(int seat) => outAt[seat] = Turn;

    /// <summary>For a game that ends with everyone in some order: the higher the better, and null for the best.</summary>
    protected void Place(int seat, int? place) => outAt[seat] = place;

    /// <summary>Points in this round; a game may give some before it is over.</summary>
    protected void Give(int seat, int count)
    {
        roundPoints[seat] += count;
        points[seat] += count;
    }

    /// <summary>The points, and then the question.</summary>
    protected void FinishRound(DateTimeOffset now)
    {
        for (var i = 0; i < Seats; i++)
        {
            Give(i, Worth * outAt.Count(o => o < (outAt[i] ?? int.MaxValue)));
        }
        // The last few fell together: of them, whoever has asked least, then whoever has fewer points, then by turns.
        asker = People.OrderByDescending(i => outAt[i] ?? int.MaxValue)
            .ThenBy(i => asks[i]).ThenBy(i => points[i]).ThenBy(i => (i + Round) % Seats).Cast<int?>().FirstOrDefault();
        if (People.Count() > 1 && questions.Count > 0) Stage = StandingStage.Asking;
        else ShowResult(now);
    }

    protected int Seat(string playerId) =>
        players.IndexOf(playerId) is var i and >= 0 ? i : throw new StandingRuleException("Not a player in this game.");

    /// <summary>−1 for someone who came in later and only watches.</summary>
    protected int SeatOrWatcher(string playerId) => players.IndexOf(playerId);

    /// <summary>Something for each player still in the room.</summary>
    protected ImmutableArray<T> ForEachHere<T>(Func<string, int, T> make) => [.. players.Select((p, i) => (p, i)).Where(x => !gone.Contains(x.i)).Select(x => make(x.p, x.i))];

    /// <summary>The board's view with everything the games share.</summary>
    protected T Fill<T>(T board, string playerId, Lang lang, DateTimeOffset now) where T : StandingView
    {
        var seat = SeatOrWatcher(playerId);
        var playing = Stage == StandingStage.Playing;
        StandingQuestion Read(Card card)
        {
            var text = card.TextFor(lang);
            return new(text.Text, text.Options);
        }
        return (T)((StandingView)board with
        {
            Stage = Stage,
            Round = Round,
            Rounds = rounds,
            Turn = Turn,
            SecondsLeft = playing ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : 0,
            Options = playing && seat >= 0 ? [.. Options(seat)] : [],
            MyPick = seat < 0 ? null : Picks.TryGetValue(seat, out var mine) ? mine : OutPick(seat),
            PlayerIds = ForEachHere((p, _) => p),
            OutIds = [.. players.Where((_, i) => !gone.Contains(i) && !IsIn(i))],
            ReadIds = [.. read.Select(i => players[i])],
            Talk = talk,
            AskerId = asker is { } a ? players[a] : null,
            Offer = Stage == StandingStage.Asking && question is null && seat == asker ? [.. Offer.Select(Read)] : [],
            Question = question is null ? null : Read(question),
            TargetId = target is { } t ? players[t] : null,
            Scores = [.. players.Select((p, i) => new StandingScore(p, points[i], roundPoints[i])).OrderByDescending(s => s.Points)],
            Winners = Stage == StandingStage.Ended ? Winners : [],
        });
    }
}
