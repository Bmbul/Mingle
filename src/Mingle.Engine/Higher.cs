using System.Collections.Immutable;

namespace Mingle.Engine;

public enum HigherStage { Rating, Guessing, Revealed, Ended }

/// <summary>Who rated themselves higher: the second card's player, the first's, or the same.</summary>
public enum HigherGuess { Second, First, Equal }

/// <param name="Traits">How many traits a game has; everyone rates themselves on each one first.</param>
/// <param name="Difference">Guess the difference (second − first, −9…+9) instead of who is higher.</param>
/// <param name="FirstOpen">The first card is face up for everyone: full points, and the second card's player sits the
/// round out. Otherwise both start face down, and opening the first one halves a player's points.</param>
public sealed record HigherSettings(int Traits = 5, bool Difference = false, bool FirstOpen = false);

/// <param name="Points">Everything this player earned.</param>
public sealed record HigherScore(string PlayerId, int Points);

/// <summary>What one guess earned this round; <paramref name="Halved"/> when the player knew a card.</summary>
public sealed record HigherResult(string PlayerId, int Points, bool Halved);

/// <summary>Both cards turned: the two scores, and what every guess earned.</summary>
public sealed record HigherReveal(int First, int Second, ImmutableArray<HigherResult> Results);

/// <summary>One player's own score on a trait.</summary>
public sealed record HigherSelfScore(string PlayerId, int Score);

/// <summary>A finished trait: everyone's self-score, highest first, for the talk at the end.</summary>
public sealed record HigherTrait(string Trait, ImmutableArray<HigherSelfScore> Scores);

public sealed record HigherView(
    HigherStage Stage,
    bool Difference,
    bool FirstOpen,
    int Round,
    int Rounds,
    string? Trait,
    /// <summary>While rating: every trait of the game, for the sliders.</summary>
    ImmutableArray<string> Traits,
    /// <summary>The players who have rated themselves on every trait.</summary>
    ImmutableArray<string> RatedIds,
    string? FirstId,
    string? SecondId,
    /// <summary>A card's score when the viewer may see it (their own, or the first card once opened); null when face down.</summary>
    int? FirstScore,
    int? SecondScore,
    /// <summary>The viewer knows a card this round (their own, or they opened one), so a right guess is worth half.</summary>
    bool Halved,
    HigherGuess? MyGuess,
    int? MyDifference,
    ImmutableArray<string> GuessedIds,
    HigherReveal? Reveal,
    ImmutableArray<HigherScore> Scores,
    ImmutableArray<HigherTrait> Results,
    ScoreRace? Race = null);

public sealed class HigherRuleException(string message) : Exception(message);

/// <summary>
/// "Higher or lower", online: everyone secretly rates themselves from 1 to 10 on a few traits ("Patience"). Then,
/// trait by trait, two players' cards are shown face down ("Ani ? · Arman ?") and everyone guesses who gave
/// themselves more (or, in the difference game, by how much: Arman − Ani, from −9 to +9). Anyone may open the first
/// card before guessing, for half the points; the two players on the cards know their own, so they always play for
/// half. The cards turn, the second player moves to the first card, the next player comes in, until everyone has been
/// on a card. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class HigherGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int Low = 1;
    public const int High = 10;
    public const int MaxDifference = High - Low;
    /// <summary>A right "who is higher".</summary>
    public const int WhoPoints = 2;

    private readonly ImmutableArray<Player> players;
    private readonly ImmutableArray<Card> cards;
    private readonly bool difference;
    private readonly bool firstOpen;
    /// <summary>The players whose cards are played: everyone, or those who had rated when the host started without the rest.</summary>
    private ImmutableArray<Player> onCards;
    /// <summary>Where each trait's order starts (drawn once), so everyone gets to be on the cards.</summary>
    private readonly int start;
    /// <summary>For each trait, the order the players' cards come out in; set when the guessing starts.</summary>
    private ImmutableArray<ImmutableArray<Player>> orders = [];
    private readonly Dictionary<string, ImmutableArray<int>> ratings = [];
    private readonly Dictionary<string, HigherGuess> whoGuesses = [];
    private readonly Dictionary<string, int> differenceGuesses = [];
    private readonly HashSet<string> opened = [];
    private readonly Dictionary<string, int> points = [];
    private HigherReveal? reveal;
    /// <summary>Everyone's total after each scored round, for the race chart at the end.</summary>
    private readonly List<IReadOnlyDictionary<string, int>> race = [];

    public HigherStage Stage { get; private set; } = HigherStage.Rating;

    /// <summary>Every trait is rated at the start, so all were seen.</summary>
    public IEnumerable<string> PlayedCardIds => cards.Select(c => c.Id);
    /// <summary>The trait being played.</summary>
    public int Trait { get; private set; }
    /// <summary>The second card's place in the trait's order (from 1: the first card is the one before it).</summary>
    public int Step { get; private set; } = 1;

    public HigherGame(IEnumerable<Player> players, IEnumerable<Card> pool, HigherSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new HigherRuleException($"At least {MinPlayers} players are needed.");
        difference = settings.Difference;
        firstOpen = settings.FirstOpen;
        var random = new Random(seed);
        cards = [.. pool.Where(c => c.KindId == CardKinds.Trait.Id).DistinctBy(c => c.Id)
            .Freshest(fresh, random).Take(Math.Clamp(settings.Traits, 1, 10))];
        if (cards.IsEmpty) throw new HigherRuleException("The chosen decks have no traits for this game.");
        onCards = this.players;
        start = random.Next(this.players.Length);
        foreach (var p in this.players) points[p.Id] = 0;
    }

    /// <summary>Rounds in the whole game: every card but the first of each trait is a second card once.</summary>
    public int Rounds => cards.Length * (onCards.Length - 1);
    public int Round => Trait * (onCards.Length - 1) + Step;

    private ImmutableArray<Player> Order => orders[Trait];
    public Player First => Order[Step - 1];
    public Player Second => Order[Step];

    /// <summary>A player's own scores, one per trait in the game's order.</summary>
    public void Rate(string playerId, IReadOnlyList<int> scores)
    {
        if (Stage != HigherStage.Rating) throw new HigherRuleException("Everyone has rated already.");
        RequirePlayer(playerId);
        if (scores.Count != cards.Length) throw new HigherRuleException("Rate yourself on every trait.");
        if (scores.Any(s => s is < Low or > High)) throw new HigherRuleException($"Pick a number from {Low} to {High}.");
        ratings[playerId] = [.. scores];
        if (players.All(p => ratings.ContainsKey(p.Id))) StartGuessing();
    }

    /// <summary>The host starts with the players who have rated; the rest (away, or gone) sit the game out.</summary>
    public void Begin()
    {
        if (Stage != HigherStage.Rating) throw new HigherRuleException("The game has already started.");
        if (ratings.Count < MinPlayers) throw new HigherRuleException($"At least {MinPlayers} players must rate themselves first.");
        onCards = [.. players.Where(p => ratings.ContainsKey(p.Id))];
        StartGuessing();
    }

    private void StartGuessing()
    {
        // Each trait starts from a different player, so everyone gets to be on the cards.
        orders = [.. cards.Select((_, i) => Enumerable.Range(0, onCards.Length)
            .Select(k => onCards[(start + i + k) % onCards.Length]).ToImmutableArray())];
        Stage = HigherStage.Guessing;
    }

    /// <summary>Opens the first card for this player only; a right guess then earns half.</summary>
    public void Open(string playerId)
    {
        RequireGuessing(playerId);
        if (firstOpen) throw new HigherRuleException("The first card is already open.");
        if (Guessed(playerId)) throw new HigherRuleException("Open the card before you guess.");
        opened.Add(playerId);
    }

    public void Guess(string playerId, HigherGuess guess)
    {
        RequireGuessing(playerId);
        RequireGuesser(playerId);
        if (difference) throw new HigherRuleException("Guess the difference in this game.");
        whoGuesses[playerId] = guess;
        RevealWhenAllIn();
    }

    public void GuessDifference(string playerId, int value)
    {
        RequireGuessing(playerId);
        RequireGuesser(playerId);
        if (!difference) throw new HigherRuleException("Guess who is higher in this game.");
        if (Math.Abs(value) > MaxDifference) throw new HigherRuleException($"Pick a difference from −{MaxDifference} to +{MaxDifference}.");
        differenceGuesses[playerId] = value;
        RevealWhenAllIn();
    }

    private bool Guessed(string playerId) => whoGuesses.ContainsKey(playerId) || differenceGuesses.ContainsKey(playerId);

    private void RevealWhenAllIn()
    {
        if (Guessers.All(p => Guessed(p.Id))) Reveal();
    }

    /// <summary>With the first card open, the second card's player knows both, so they sit the round out.</summary>
    private IEnumerable<Player> Guessers => firstOpen ? onCards.Where(p => p.Id != Second.Id) : onCards;

    /// <summary>
    /// Whether a player plays this round for half. With both cards face down: they are on a card (they know their own) or
    /// opened the first one. With the first card open, everyone sees the same, so nobody does.
    /// </summary>
    private bool HalvedFor(string playerId) => !firstOpen && (opened.Contains(playerId) || playerId == First.Id || playerId == Second.Id);

    /// <summary>Both cards turn; the host may do it before everyone has guessed.</summary>
    public void Reveal()
    {
        if (Stage != HigherStage.Guessing) throw new HigherRuleException("Not the time to reveal.");
        var first = ScoreOf(First);
        var second = ScoreOf(Second);
        var results = players.Where(p => Guessed(p.Id)).Select(p =>
        {
            var full = difference ? DifferencePoints(Math.Abs(differenceGuesses[p.Id] - (second - first))) : WhoRight(whoGuesses[p.Id], first, second) ? WhoPoints : 0;
            var halved = HalvedFor(p.Id);
            return new HigherResult(p.Id, halved ? full / 2 : full, halved);
        }).ToImmutableArray();
        foreach (var r in results) points[r.PlayerId] += r.Points;
        race.Add(new Dictionary<string, int>(points));
        reveal = new HigherReveal(first, second, results);
        Stage = HigherStage.Revealed;
    }

    private static bool WhoRight(HigherGuess guess, int first, int second) => guess switch
    {
        HigherGuess.Second => second > first,
        HigherGuess.First => first > second,
        _ => first == second,
    };

    /// <summary>4 for the exact difference, 3 for one off, 2 for two off, 1 for three off.</summary>
    public static int DifferencePoints(int distance) => Math.Max(0, 4 - distance);

    public void Next()
    {
        if (Stage != HigherStage.Revealed) throw new HigherRuleException("Turn the cards first.");
        whoGuesses.Clear();
        differenceGuesses.Clear();
        opened.Clear();
        reveal = null;
        if (Step + 1 < onCards.Length) Step++;
        else if (Trait + 1 < cards.Length) (Trait, Step) = (Trait + 1, 1);
        else { Stage = HigherStage.Ended; return; }
        Stage = HigherStage.Guessing;
    }

    public void End() => Stage = HigherStage.Ended;

    private int ScoreOf(Player player) => ratings[player.Id][Trait];

    public ImmutableArray<HigherScore> Scores =>
        [.. players.Select(p => new HigherScore(p.Id, points[p.Id])).OrderByDescending(s => s.Points)];

    /// <summary>Every trait with everyone's self-scores, once the game is over.</summary>
    private ImmutableArray<HigherTrait> Results(Lang lang) =>
        [.. cards.Select((card, i) => new HigherTrait(card.TextFor(lang).Text,
            [.. players.Where(p => ratings.ContainsKey(p.Id)).Select(p => new HigherSelfScore(p.Id, ratings[p.Id][i])).OrderByDescending(x => x.Score)]))];

    public HigherView ForPlayer(string playerId, Lang lang) =>
        Build(playerId, lang) with { Race = ScoreRace.From(race) };

    private HigherView Build(string playerId, Lang lang)
    {
        var playing = Stage is HigherStage.Guessing or HigherStage.Revealed;
        int? Seen(Player card) => playing && (playerId == card.Id || (card == First && (firstOpen || opened.Contains(playerId))) || Stage == HigherStage.Revealed)
            ? ScoreOf(card) : null;
        return new(
            Stage,
            difference,
            firstOpen,
            playing ? Round : Stage == HigherStage.Ended ? Rounds : 0,
            Rounds,
            playing ? cards[Trait].TextFor(lang).Text : null,
            Stage == HigherStage.Rating ? [.. cards.Select(c => c.TextFor(lang).Text)] : [],
            [.. players.Where(p => ratings.ContainsKey(p.Id)).Select(p => p.Id)],
            playing ? First.Id : null,
            playing ? Second.Id : null,
            playing ? Seen(First) : null,
            playing ? Seen(Second) : null,
            playing && HalvedFor(playerId),
            whoGuesses.TryGetValue(playerId, out var who) ? who : null,
            differenceGuesses.TryGetValue(playerId, out var diff) ? diff : null,
            [.. players.Where(p => Guessed(p.Id)).Select(p => p.Id)],
            reveal,
            Stage == HigherStage.Rating ? [] : Scores,
            Stage == HigherStage.Ended ? Results(lang) : []);
    }

    private void RequirePlayer(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new HigherRuleException("You are not in this game.");
    }

    private void RequireGuesser(string playerId)
    {
        if (Guessers.All(p => p.Id != playerId)) throw new HigherRuleException("It is your own card: let the others guess.");
    }

    private void RequireGuessing(string playerId)
    {
        if (Stage != HigherStage.Guessing) throw new HigherRuleException("Not the time to guess.");
        RequirePlayer(playerId);
    }
}
