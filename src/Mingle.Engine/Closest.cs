using System.Collections.Immutable;
using System.Globalization;

namespace Mingle.Engine;

public enum ClosestStage { Guessing, Revealed, Ended }

/// <param name="Cards">How many cards the game plays.</param>
public sealed record ClosestSettings(int Cards = 20);

/// <summary>One player's guess and what it earned.</summary>
public sealed record ClosestGuess(string PlayerId, double Value, int Points);

/// <param name="Note">A "did you know" line for a fact card; null for a live card.</param>
/// <param name="Guesses">Every guess, smallest first.</param>
public sealed record ClosestReveal(double Answer, string? Note, ImmutableArray<ClosestGuess> Guesses);

/// <param name="Exact">Guesses that hit the answer exactly.</param>
/// <param name="Wins">Rounds where this player was the closest.</param>
public sealed record ClosestScore(string PlayerId, int Points, int Exact, int Wins);

/// <param name="Live">A live card: a number about <see cref="SubjectId"/>, who gives the answer from their phone.</param>
/// <param name="AnswerGiven">On a live card, whether the player it is about has entered the real number yet.</param>
public sealed record ClosestView(
    ClosestStage Stage,
    int Round,
    int Rounds,
    bool Live,
    string? SubjectId,
    string? Prompt,
    double? MyGuess,
    ImmutableArray<string> GuessedIds,
    ImmutableArray<string> GuesserIds,
    bool AnswerGiven,
    ClosestReveal? Reveal,
    ImmutableArray<ClosestScore> Scores,
    ScoreRace? Race = null);

public sealed class ClosestRuleException(string message) : Exception(message);

/// <summary>
/// "Closest wins": a number to guess, either live about someone at the table ("How many photos are in Ani's
/// gallery?", Ani checks her phone and enters it) or a fun fact with its answer on the card. Everyone else picks a
/// number; the reveal puts every guess next to the answer. An exact hit scores 5, the closest guess 3 (ties all
/// score), and anything within 10% of the answer 1. Not thread-safe: a room or a session calls it one move at a time.
/// </summary>
public sealed class ClosestGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const double MaxNumber = 1_000_000_000;
    public const int ExactPoints = 5;
    public const int ClosestPoints = 3;
    public const int NearPoints = 1;

    private sealed record Round(int Card, string? SubjectId, double Answer, ImmutableArray<ClosestGuess> Guesses);

    private readonly ImmutableArray<Player> players;
    private readonly ImmutableArray<Card> cards;
    /// <summary>Who each live card is about, in card order (null for fact cards).</summary>
    private readonly ImmutableArray<string?> subjects;
    private readonly Dictionary<string, double> guesses = [];
    private readonly List<Round> rounds = [];
    private double? liveAnswer;

    public ClosestStage Stage { get; private set; } = ClosestStage.Guessing;
    public int Index { get; private set; }

    /// <summary>The cards shown so far, the current one too.</summary>
    public IEnumerable<string> PlayedCardIds => cards.Take(Math.Min(Index + 1, cards.Length)).Select(c => c.Id);
    public int Count => cards.Length;

    public ClosestGame(IEnumerable<Player> players, IEnumerable<Card> pool, ClosestSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new ClosestRuleException($"At least {MinPlayers} players are needed.");
        var random = new Random(seed);
        cards = [.. pool.Where(Playable).DistinctBy(c => c.Id).Freshest(fresh, random).Take(Math.Clamp(settings.Cards, 1, 40))];
        if (cards.IsEmpty) throw new ClosestRuleException("The chosen decks have no cards for this game.");

        // Live cards take turns over the players, in a shuffled order, so everyone's phone gets asked.
        var order = this.players.OrderBy(_ => random.Next()).Select(p => p.Id).ToList();
        var next = 0;
        subjects = [.. cards.Select(c => c.KindId == CardKinds.LiveNumber.Id ? order[next++ % order.Count] : null)];
    }

    /// <summary>A live card names a player; a fact card has its answer and a "did you know" line in every language.</summary>
    public static bool Playable(Card card) =>
        card.KindId == CardKinds.LiveNumber.Id && card.Texts.Values.All(t => PlayerSlot.In(t.Text)) ||
        card.KindId == CardKinds.NumberFact.Id && !card.Texts.IsEmpty &&
        card.Texts.Values.All(t => t.Options.Length >= 2 && TryParseNumber(t.Options[0], out _));

    /// <summary>A plain number ("15", "3.5", "100 000"), as fact cards hold their answer.</summary>
    public static bool TryParseNumber(string? text, out double value)
    {
        var cleaned = (text ?? "").Replace(" ", "").Replace(" ", "").Replace(",", "");
        return double.TryParse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0 && value <= MaxNumber;
    }

    private Card Current => cards[Index];
    public bool IsLive => Stage != ClosestStage.Ended && Current.KindId == CardKinds.LiveNumber.Id;

    /// <summary>Who the live card is about (they answer instead of guessing); null on a fact card.</summary>
    public string? SubjectId => Stage == ClosestStage.Ended ? null : subjects[Index];

    /// <summary>Who guesses this round: everyone, except the player a live card is about.</summary>
    public IEnumerable<Player> Guessers => players.Where(p => p.Id != SubjectId);

    public void Guess(string playerId, double value)
    {
        RequireStage(ClosestStage.Guessing);
        if (players.All(p => p.Id != playerId)) throw new ClosestRuleException("You are not in this game.");
        if (playerId == SubjectId) throw new ClosestRuleException("This card is about you: enter the real number instead.");
        CheckNumber(value);
        guesses[playerId] = value;
        RevealWhenEveryoneIsIn();
    }

    /// <summary>The player a live card is about enters the real number from their phone.</summary>
    public void Answer(string playerId, double value)
    {
        RequireStage(ClosestStage.Guessing);
        if (!IsLive) throw new ClosestRuleException("This card has its answer already.");
        if (playerId != SubjectId) throw new ClosestRuleException("Only the player this card is about knows the answer.");
        CheckNumber(value);
        liveAnswer = value;
        RevealWhenEveryoneIsIn();
    }

    public bool CanReveal => Stage == ClosestStage.Guessing && guesses.Count > 0 && (!IsLive || liveAnswer is not null);

    /// <summary>Shows the answer and every guess. The host may do it before everyone has guessed.</summary>
    public void Reveal()
    {
        RequireStage(ClosestStage.Guessing);
        if (IsLive && liveAnswer is null) throw new ClosestRuleException("The answer is not in yet.");
        if (guesses.Count == 0) throw new ClosestRuleException("Nobody has guessed yet.");
        var answer = IsLive ? liveAnswer!.Value : FactAnswer(Current);
        var best = guesses.Values.Min(g => Math.Abs(g - answer));
        var scored = guesses
            .Select(g => new ClosestGuess(g.Key, g.Value, PointsFor(Math.Abs(g.Value - answer), best, answer)))
            .OrderBy(g => g.Value)
            .ToImmutableArray();
        rounds.Add(new Round(Index, SubjectId, answer, scored));
        race.Add(Scores.ToDictionary(s => s.PlayerId, s => s.Points));
        Stage = ClosestStage.Revealed;
    }

    /// <summary>5 for exact, 3 for the closest guess (ties share it), 1 for within 10% of the answer.</summary>
    public static int PointsFor(double distance, double best, double answer)
    {
        if (distance == 0) return ExactPoints;
        if (distance == best) return ClosestPoints;
        return distance <= Math.Abs(answer) * 0.1 ? NearPoints : 0;
    }

    /// <summary>On to the next card. A card nobody could play (no guesses, no answer) is skipped without points.</summary>
    /// <summary>Everyone's total after each scored round, for the race chart at the end.</summary>
    private readonly List<IReadOnlyDictionary<string, int>> race = [];

    public void Next()
    {
        if (Stage == ClosestStage.Ended) throw new ClosestRuleException("The game is over.");
        Index++;
        guesses.Clear();
        liveAnswer = null;
        Stage = Index < cards.Length ? ClosestStage.Guessing : ClosestStage.Ended;
    }

    public void End() => Stage = ClosestStage.Ended;

    public ImmutableArray<ClosestScore> Scores =>
        [.. players.Select(p =>
        {
            var mine = rounds.SelectMany(r => r.Guesses).Where(g => g.PlayerId == p.Id).ToList();
            return new ClosestScore(p.Id, mine.Sum(g => g.Points), mine.Count(g => g.Points == ExactPoints),
                mine.Count(g => g.Points >= ClosestPoints));
        }).OrderByDescending(s => s.Points).ThenByDescending(s => s.Wins)];

    public ClosestView ForPlayer(string playerId, Lang lang) =>
        Build(playerId, lang) with { Race = ScoreRace.From(race) };

    private ClosestView Build(string playerId, Lang lang)
    {
        var live = IsLive;
        var current = Stage == ClosestStage.Revealed ? rounds[^1] : null;
        return new(
            Stage,
            Math.Min(Index + 1, cards.Length),
            cards.Length,
            live,
            SubjectId,
            Stage == ClosestStage.Ended ? null : Prompt(lang),
            guesses.TryGetValue(playerId, out var mine) ? mine : null,
            [.. players.Where(p => guesses.ContainsKey(p.Id)).Select(p => p.Id)],
            [.. Guessers.Select(p => p.Id)],
            liveAnswer is not null,
            current is null ? null : new ClosestReveal(current.Answer, live ? null : Note(lang), current.Guesses),
            rounds.Count == 0 ? [] : Scores);
    }

    /// <summary>The card in a language, with the player's name in a live card.</summary>
    public string Prompt(Lang lang) =>
        Current.TextFor(lang, SubjectId is { } id ? players.First(p => p.Id == id).Name : null).Text;

    private string? Note(Lang lang) => Current.TextFor(lang).Options is { Length: >= 2 } o ? o[1] : null;

    private static double FactAnswer(Card card) =>
        card.Texts.Values.Select(t => TryParseNumber(t.Options[0], out var v) ? v : (double?)null).First(v => v is not null)!.Value;

    private void RevealWhenEveryoneIsIn()
    {
        if (Guessers.All(p => guesses.ContainsKey(p.Id)) && (!IsLive || liveAnswer is not null)) Reveal();
    }

    private static void CheckNumber(double value)
    {
        if (double.IsNaN(value) || value < 0 || value > MaxNumber) throw new ClosestRuleException("Pick a number from 0 to a billion.");
    }

    private void RequireStage(ClosestStage stage)
    {
        if (Stage != stage) throw new ClosestRuleException(stage == ClosestStage.Guessing ? "The answer is already out." : "Not now.");
    }
}
