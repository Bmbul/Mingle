using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>Answering: who has done it. Guessing (online): who do you think they are. Revealed: names and a storyteller.</summary>
public enum NeverStage { Answering, Guessing, Revealed, Ended }

/// <param name="Rounds">How many statements the game plays.</param>
/// <param name="Depths">The levels to play: 1 light, 2 personal, 3 bold; none means light and personal.</param>
public sealed record NeverSettings(int Rounds = 20, ImmutableArray<int> Depths = default)
{
    public ImmutableArray<int> Depths { get; init; } = Depths.IsDefaultOrEmpty ? [1, 2] : Depths;
}

/// <param name="Points">Online: one for every player rightly guessed, and, with three or more players, one for owning up to having done it.</param>
/// <param name="Done">How many of the statements this player has done (for 🔥 and 😇 at the end).</param>
/// <param name="Round">After a reveal: the points this statement earned; null at other times.</param>
public sealed record NeverScore(string PlayerId, int Points, int Done, int? Round = null);

/// <summary>Everything one player's screen needs; online nobody sees who has done it until the reveal.</summary>
/// <param name="HaveCount">Online, once everyone has answered: how many have done it.</param>
/// <param name="PicksNeeded">Online, while guessing: how many other players this player should pick.</param>
/// <param name="HaveIds">After the reveal: who has done it.</param>
/// <param name="Storyteller">After the reveal: who the app suggests tells the story.</param>
/// <param name="Pair">Online with two players: each also guesses the other's answer, and no count is shown.</param>
/// <param name="RightIds">With two players, after the reveal: who guessed the other's answer right.</param>
public sealed record NeverView(
    NeverStage Stage,
    int Number,
    int Count,
    int Depth,
    string? Statement,
    bool? MyAnswer,
    ImmutableArray<string> AnsweredIds,
    int HaveCount,
    int PicksNeeded,
    ImmutableArray<string> MyPicks,
    ImmutableArray<string> GuessedIds,
    ImmutableArray<string> HaveIds,
    string? Storyteller,
    ImmutableArray<NeverScore> Scores,
    bool Pair = false,
    ImmutableArray<string> RightIds = default,
    ImmutableArray<string> GuesserIds = default,
    ScoreRace? Race = null)
{
    /// <summary>While guessing: who has someone to guess, so the others can see who is still at it.</summary>
    public ImmutableArray<string> GuesserIds { get; init; } = GuesserIds.IsDefault ? [] : GuesserIds;
}

public sealed class NeverRuleException(string message) : Exception(message);

/// <summary>
/// «Ես երբեք…» / Never have I ever: a statement ("I have never fallen asleep in a cinema") and everyone who has done
/// it owns up. On one phone it is open (<c>secret: false</c>): the phone holder taps who has, and the app picks someone
/// to tell the story. Online everyone answers in secret, the screen shows only how many, and everyone guesses who, a
/// point for each right name. Online with two players a count would give the answer away, so instead each player
/// also guesses whether the other has done it, a point for a right guess, and both answers come out together.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class NeverGame : IPlaysCards
{
    public const int MinPlayers = 2;

    private readonly ImmutableArray<Player> players;
    private readonly ImmutableArray<Card> cards;
    private readonly Random random;
    private readonly Dictionary<string, bool> answers = [];
    private readonly Dictionary<string, ImmutableArray<string>> picks = [];
    private readonly Dictionary<string, int> points;
    private readonly Dictionary<string, int> done;
    private string? storyteller;
    /// <summary>What the revealed statement earned each player; null until the reveal.</summary>
    private Dictionary<string, int>? roundGain;
    /// <summary>Everyone's total after each scored round, for the race chart at the end.</summary>
    private readonly List<IReadOnlyDictionary<string, int>> race = [];

    public bool Secret { get; }

    /// <summary>Online with two players: each guesses the other's answer while answering.</summary>
    public bool Pair => Secret && players.Length == 2;
    public NeverStage Stage { get; private set; } = NeverStage.Answering;
    public int Index { get; private set; }

    /// <summary>The cards shown so far, the current one too.</summary>
    public IEnumerable<string> PlayedCardIds => cards.Take(Math.Min(Index + 1, cards.Length)).Select(c => c.Id);
    public int Count => cards.Length;
    public ImmutableArray<Player> Players => players;

    public NeverGame(IEnumerable<Player> players, IEnumerable<Card> pool, NeverSettings settings, int seed, bool secret = true, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new NeverRuleException($"At least {MinPlayers} players are needed.");
        random = new Random(seed);
        var depths = settings.Depths;
        // Light first, bolder later, shuffled within each level.
        cards = [.. pool.Where(c => c.KindId == CardKinds.NeverHaveI.Id && depths.Contains(c.Depth)).DistinctBy(c => c.Id)
            .Freshest(fresh, random).Take(Math.Max(1, settings.Rounds)).OrderBy(c => c.Depth)];
        if (cards.IsEmpty) throw new NeverRuleException("The chosen decks have no statements at these levels.");
        Secret = secret;
        points = this.players.ToDictionary(p => p.Id, _ => 0);
        done = this.players.ToDictionary(p => p.Id, _ => 0);
    }

    public Card? Card => Stage == NeverStage.Ended ? null : cards[Index];

    public string? Statement(Lang lang) => Card?.TextFor(lang).Text;

    /// <summary>The statement after this one, shown under the top card; null on the last.</summary>
    public Card? NextCard => Stage != NeverStage.Ended && Index + 1 < cards.Length ? cards[Index + 1] : null;

    public bool? AnswerOf(string playerId) => answers.TryGetValue(playerId, out var has) ? has : null;

    public ImmutableArray<string> HaveIds => [.. players.Where(p => answers.GetValueOrDefault(p.Id)).Select(p => p.Id)];

    public string? Storyteller => storyteller;

    /// <summary>
    /// A player's answer. Online it is secret, and when everyone has answered the guessing starts; on one phone the
    /// phone holder taps each player who has (and can tap again to take it back).
    /// </summary>
    public void Answer(string playerId, bool has)
    {
        RequireStage(NeverStage.Answering);
        Require(playerId);
        answers[playerId] = has;
        if (Pair) { if (PairAllIn) Reveal(); }
        else if (Secret && players.All(p => answers.ContainsKey(p.Id))) StartGuessing();
    }

    /// <summary>How many other players this one should pick: everyone who has, minus themselves.</summary>
    public int PicksNeeded(string playerId) => HaveIds.Length - (answers.GetValueOrDefault(playerId) ? 1 : 0);

    /// <summary>Who still has to guess: nobody has something to guess when none or all of the others have done it.</summary>
    private ImmutableArray<string> Guessers =>
        [.. players.Where(p => PicksNeeded(p.Id) > 0 && PicksNeeded(p.Id) < players.Length - 1).Select(p => p.Id)];

    /// <summary>Online: on to the guessing (the host may start it without a missing answer).</summary>
    public void StartGuessing()
    {
        RequireStage(NeverStage.Answering);
        if (!Secret || Pair) { Reveal(); return; }
        Stage = NeverStage.Guessing;
        if (Guessers.IsEmpty) Reveal();
    }

    /// <summary>Online: the players this one thinks have done it. When every guesser is in, the names come out.</summary>
    /// <remarks>With two players this is the guess about the other one, sent while answering: the other's id for
    /// "has done it", none for "hasn't".</remarks>
    public void Guess(string playerId, IReadOnlyCollection<string> ids)
    {
        RequireStage(Pair ? NeverStage.Answering : NeverStage.Guessing);
        Require(playerId);
        var chosen = (ids ?? []).Distinct().ToImmutableArray();
        if (chosen.Contains(playerId) || chosen.Any(id => players.All(p => p.Id != id)))
            throw new NeverRuleException("Pick other players.");
        if (Pair)
        {
            picks[playerId] = chosen;
            if (PairAllIn) Reveal();
            return;
        }
        if (chosen.Length != PicksNeeded(playerId)) throw new NeverRuleException($"Pick {PicksNeeded(playerId)}.");
        picks[playerId] = chosen;
        if (Guessers.All(picks.ContainsKey)) Reveal();
    }

    private bool PairAllIn => players.All(p => answers.ContainsKey(p.Id) && picks.ContainsKey(p.Id));

    private string Other(string playerId) => players.First(p => p.Id != playerId).Id;

    /// <summary>With two players: whether this player's guess about the other was right (null without a guess or an answer).</summary>
    private bool? GuessedRight(string playerId) =>
        picks.TryGetValue(playerId, out var chosen) && answers.TryGetValue(Other(playerId), out var has)
            ? chosen.Contains(Other(playerId)) == has
            : null;

    /// <summary>The names come out, with someone to tell the story. In a group the host may do it before every guess is in; two players both answer first.</summary>
    public void Reveal()
    {
        if (Stage is not (NeverStage.Answering or NeverStage.Guessing)) throw new NeverRuleException("Not now.");
        if (Pair && !PairAllIn) throw new NeverRuleException("Both answer first.");
        var have = HaveIds;
        var gain = players.ToDictionary(p => p.Id, _ => 0);
        // In a group owning up is worth a point too, so having done it is never a loss. With two only the guess counts.
        foreach (var id in have) { done[id]++; if (!Pair) gain[id]++; }
        if (Pair)
        {
            foreach (var guesser in picks.Keys)
                if (GuessedRight(guesser) == true) gain[guesser]++;
        }
        else
        {
            foreach (var (guesser, chosen) in picks)
                gain[guesser] += chosen.Count(have.Contains);
        }
        foreach (var (id, n) in gain) points[id] += n;
        roundGain = gain;
        race.Add(new Dictionary<string, int>(points));
        storyteller = have.IsEmpty ? null : have[random.Next(have.Length)];
        Stage = NeverStage.Revealed;
    }

    public void Next()
    {
        if (Stage == NeverStage.Ended) throw new NeverRuleException("The game is over.");
        if (Stage != NeverStage.Revealed) Reveal();
        Index++;
        answers.Clear();
        picks.Clear();
        storyteller = null;
        roundGain = null;
        Stage = Index < cards.Length ? NeverStage.Answering : NeverStage.Ended;
    }

    public void End()
    {
        roundGain = null;
        Stage = NeverStage.Ended;
    }

    public ImmutableArray<NeverScore> Scores =>
        [.. players.Select(p => new NeverScore(p.Id, points[p.Id], done[p.Id], roundGain?[p.Id])).OrderByDescending(s => s.Points).ThenByDescending(s => s.Done)];

    public NeverView ForPlayer(string playerId, Lang lang) =>
        Build(playerId, lang) with { Race = ScoreRace.From(race) };

    private NeverView Build(string playerId, Lang lang)
    {
        var revealed = Stage == NeverStage.Revealed;
        var countKnown = (Stage is NeverStage.Guessing or NeverStage.Revealed) && !Pair;
        return new NeverView(
            Stage,
            Math.Min(Index + 1, cards.Length),
            cards.Length,
            Card?.Depth ?? 0,
            Statement(lang),
            AnswerOf(playerId),
            // With two players "answered" means the answer and the guess are both in.
            [.. players.Where(p => answers.ContainsKey(p.Id) && (!Pair || picks.ContainsKey(p.Id))).Select(p => p.Id)],
            countKnown ? HaveIds.Length : 0,
            Stage == NeverStage.Guessing && Guessers.Contains(playerId) ? PicksNeeded(playerId) : 0,
            picks.GetValueOrDefault(playerId, []),
            [.. players.Where(p => picks.ContainsKey(p.Id)).Select(p => p.Id)],
            revealed || !Secret ? HaveIds : [],
            revealed ? storyteller : null,
            Scores,
            Pair,
            revealed && Pair ? [.. players.Where(p => GuessedRight(p.Id) == true).Select(p => p.Id)] : [],
            Stage == NeverStage.Guessing ? Guessers : []);
    }

    private void RequireStage(NeverStage stage)
    {
        if (Stage != stage) throw new NeverRuleException(stage == NeverStage.Answering ? "The answers are already in." : "Not now.");
    }

    private void Require(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new NeverRuleException("You are not in this game.");
    }
}
