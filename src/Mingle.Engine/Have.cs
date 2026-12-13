using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Words">Things on a board; more when there are more players than that.</param>
public sealed record HaveSettings(int Boards = 3, int Words = 16, int TurnSeconds = 60, int ChooseSeconds = 30);

/// <summary>Choosing: everyone picks their secret thing. Asking: one player at a time asks or guesses.</summary>
public enum HaveStage { Choosing, Asking, Result, Ended }

public enum HaveAnswer { Yes, SortOf, No }

/// <summary>The last thing that happened, for every phone: an answer, or a guess at <paramref name="Word"/>.</summary>
public sealed record HaveNews(string AskerId, string TargetId, HaveAnswer? Answer, int? Word = null, bool Right = false);

/// <summary>A thing everyone knows about. <paramref name="FinderId"/> is null for what only the board's end showed.</summary>
public sealed record HaveThing(string PlayerId, int Word, string? FinderId);

/// <param name="Round">Points from this board.</param>
public sealed record HaveScore(string PlayerId, int Points, int Round);

/// <summary>One player's screen; nobody else's thing is in it until it is found or the board is over.</summary>
/// <param name="Offer">The words I can choose from, as places on the board.</param>
/// <param name="TargetId">Who is being asked now.</param>
/// <param name="Hidden">Whose thing is still a secret.</param>
public sealed record HaveView(
    HaveStage Stage,
    int Board,
    int Boards,
    ImmutableArray<string> Words,
    ImmutableArray<int> Offer,
    int? MyWord,
    ImmutableArray<string> ChosenIds,
    string? AskerId,
    string? TargetId,
    HaveNews? News,
    ImmutableArray<string> Hidden,
    ImmutableArray<HaveThing> Things,
    ImmutableArray<HaveScore> Scores,
    int? SecondsLeft);

public sealed class HaveRuleException(string message) : Exception(message);

/// <summary>
/// «Ի՞նչ ունեմ» (What do I have?), with Spy's words: everyone has a secret thing from the same board. In turns they ask one another anything out loud, the
/// answer is an honest yes, no or sort of, and a turn can be used to say what somebody has: a point when right, a lost
/// turn when wrong. The board is over when one player at most is still hidden. Not thread-safe.
/// </summary>
public sealed class HaveGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int OfferSize = 3;
    /// <summary>For the last one hidden, when there are more than two players.</summary>
    public const int HiddenPoints = 2;

    private readonly ImmutableArray<Player> players;
    private readonly HaveSettings settings;
    private readonly Random random;
    private readonly ImmutableArray<Card> pool;
    private readonly Queue<Card> deck = new();
    private readonly HashSet<string> played = [];
    private readonly Dictionary<string, int> points = [];
    private readonly Dictionary<string, int> round = [];
    private readonly Dictionary<string, ImmutableArray<int>> offers = [];
    private readonly Dictionary<string, int> chosen = [];
    private readonly Dictionary<string, string> foundBy = [];
    private readonly HashSet<string> losesTurn = [];
    private readonly HashSet<string> gone = [];
    private ImmutableArray<Card> words = [];
    private int turn;
    private string? target;
    private HaveNews? news;
    private DateTimeOffset deadline;

    public HaveStage Stage { get; private set; }
    public int Board { get; private set; }

    public HaveGame(IEnumerable<Player> players, IEnumerable<Card> cards, HaveSettings settings, int seed, DateTimeOffset now, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new HaveRuleException($"At least {MinPlayers} players are needed.");
        this.settings = settings;
        random = new Random(seed);
        var langs = this.players.Select(p => p.Lang).Distinct().ToList();
        pool = [.. cards.Where(c => c.Kind == CardKinds.SpyWord && langs.All(c.Supports)).DistinctBy(c => c.Id)
            .OrderBy((fresh ?? CardFreshness.None).Rank).ThenBy(_ => random.Next())];
        if (pool.Length < Size) throw new HaveRuleException("There are not enough words in everyone's language.");
        foreach (var p in this.players) points[p.Id] = 0;
        StartBoard(now);
    }

    private int Size => Math.Max(settings.Words, players.Length);

    public IEnumerable<string> PlayedCardIds => played;

    private string Asker => players[turn].Id;
    private bool IsHidden(string id) => !gone.Contains(id) && chosen.ContainsKey(id) && !foundBy.ContainsKey(id);
    private IEnumerable<string> Hidden => players.Select(p => p.Id).Where(IsHidden);

    /// <summary>My secret thing; can change until everyone has one. Whoever left and is back plays on with a new board.</summary>
    public void Choose(string playerId, int word, DateTimeOffset now)
    {
        Need(HaveStage.Choosing);
        if (!offers.TryGetValue(playerId, out var offer)) throw new HaveRuleException("Not a player in this game.");
        if (!offer.Contains(word)) throw new HaveRuleException("Not one of your words.");
        gone.Remove(playerId);
        chosen[playerId] = word;
        BeginWhenChosen(now);
    }

    /// <summary>The asker turns to somebody whose thing is still a secret; can change until they answer.</summary>
    public void Ask(string playerId, string targetId)
    {
        NeedTurn(playerId);
        NeedTarget(playerId, targetId);
        target = targetId;
    }

    public void Answer(string playerId, HaveAnswer answer, DateTimeOffset now)
    {
        Need(HaveStage.Asking);
        if (target != playerId) throw new HaveRuleException("Nobody asked you.");
        if (!Enum.IsDefined(answer)) throw new HaveRuleException("No such answer.");
        news = new(Asker, playerId, answer);
        NextTurn(now);
    }

    /// <summary>The asker says what somebody has, instead of asking.</summary>
    public void Guess(string playerId, string targetId, int word, DateTimeOffset now)
    {
        NeedTurn(playerId);
        NeedTarget(playerId, targetId);
        if (word < 0 || word >= words.Length) throw new HaveRuleException("No such word.");
        var right = chosen[targetId] == word;
        news = new(playerId, targetId, null, word, right);
        if (!right) losesTurn.Add(playerId);
        else
        {
            foundBy[targetId] = playerId;
            Score(playerId, 1);
            if (EndBoardWhenFound()) return;
        }
        NextTurn(now);
    }

    /// <summary>The time for this step is up. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (now < deadline) return;
        if (Stage == HaveStage.Asking) NextTurn(now);
        else if (Stage == HaveStage.Choosing)
        {
            foreach (var p in players.Where(p => !gone.Contains(p.Id) && !chosen.ContainsKey(p.Id)))
                chosen[p.Id] = offers[p.Id][random.Next(offers[p.Id].Length)];
            BeginWhenChosen(now);
        }
    }

    /// <summary>After a board's result: the next board, or the end.</summary>
    public void Next(DateTimeOffset now)
    {
        Need(HaveStage.Result);
        if (Board >= settings.Boards) Stage = HaveStage.Ended;
        else StartBoard(now);
    }

    /// <summary>A player left for good; with one left there is nobody to ask.</summary>
    public void Leave(string playerId, DateTimeOffset now)
    {
        if (Stage == HaveStage.Ended || !points.ContainsKey(playerId)) return;
        gone.Add(playerId);
        if (players.Length - gone.Count < MinPlayers)
        {
            Stage = HaveStage.Ended;
            return;
        }
        if (Stage == HaveStage.Choosing) BeginWhenChosen(now);
        if (Stage != HaveStage.Asking || EndBoardWhenFound()) return;
        if (Asker == playerId) NextTurn(now);
        else if (target == playerId) target = OnlyTarget();
    }

    public void End() => Stage = HaveStage.Ended;

    private void StartBoard(DateTimeOffset now)
    {
        Board++;
        var next = new List<Card>();
        while (next.Count < Size)
        {
            // All played: the words start over, without two of the same on one board.
            if (deck.Count == 0) foreach (var card in pool.Where(c => !next.Contains(c))) deck.Enqueue(card);
            next.Add(deck.Dequeue());
        }
        words = [.. next.OrderBy(_ => random.Next())];
        played.UnionWith(words.Select(w => w.Id));
        // Nobody is offered a word another player could have, so no two have the same thing.
        var each = Math.Min(OfferSize, words.Length / players.Length);
        var places = Enumerable.Range(0, words.Length).OrderBy(_ => random.Next()).Chunk(each).ToList();
        for (var i = 0; i < players.Length; i++) offers[players[i].Id] = [.. places[i]];
        chosen.Clear();
        foundBy.Clear();
        losesTurn.Clear();
        round.Clear();
        news = null;
        target = null;
        Stage = HaveStage.Choosing;
        deadline = now.AddSeconds(settings.ChooseSeconds);
    }

    private void BeginWhenChosen(DateTimeOffset now)
    {
        if (players.Any(p => !gone.Contains(p.Id) && !chosen.ContainsKey(p.Id))) return;
        Stage = HaveStage.Asking;
        turn = (Board - 2 + players.Length) % players.Length; // the one before this board's first
        NextTurn(now);
    }

    private void NextTurn(DateTimeOffset now)
    {
        do turn = (turn + 1) % players.Length;
        while (gone.Contains(Asker) || losesTurn.Remove(Asker));
        target = OnlyTarget();
        deadline = now.AddSeconds(settings.TurnSeconds);
    }

    /// <summary>With one player to ask there is nothing to pick.</summary>
    private string? OnlyTarget() => Hidden.Where(id => id != Asker).ToList() is [var only] ? only : null;

    private bool EndBoardWhenFound()
    {
        if (Hidden.ToList() is not { Count: <= 1 } left) return false;
        if (players.Length > MinPlayers && left is [var last]) Score(last, HiddenPoints);
        target = null;
        Stage = HaveStage.Result;
        return true;
    }

    private void Score(string playerId, int add)
    {
        points[playerId] += add;
        round[playerId] = round.GetValueOrDefault(playerId) + add;
    }

    private void Need(HaveStage stage)
    {
        if (Stage != stage) throw new HaveRuleException("Not the time.");
    }

    private void NeedTurn(string playerId)
    {
        Need(HaveStage.Asking);
        if (Asker != playerId) throw new HaveRuleException("Not your turn.");
    }

    private void NeedTarget(string playerId, string targetId)
    {
        if (targetId == playerId || !IsHidden(targetId)) throw new HaveRuleException("Pick somebody who is still hidden.");
    }

    public HaveView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var over = Stage is HaveStage.Result or HaveStage.Ended;
        return new(
            Stage,
            Board,
            settings.Boards,
            [.. words.Select(w => w.TextFor(lang).Text)],
            offers.GetValueOrDefault(playerId, []),
            chosen.TryGetValue(playerId, out var mine) ? mine : null,
            [.. chosen.Keys],
            Stage == HaveStage.Asking ? Asker : null,
            target,
            news,
            [.. Hidden],
            [.. players.Where(p => chosen.ContainsKey(p.Id) && (over || foundBy.ContainsKey(p.Id)))
                .Select(p => new HaveThing(p.Id, chosen[p.Id], foundBy.GetValueOrDefault(p.Id)))],
            [.. players.Select(p => new HaveScore(p.Id, points[p.Id], round.GetValueOrDefault(p.Id)))],
            over ? null : Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)));
    }
}
