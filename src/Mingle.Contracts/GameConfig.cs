using System.Collections.Immutable;

namespace Mingle.Contracts;

/// <summary>How the score list looks in every scored game.</summary>
public enum ScoreStyle
{
    /// <summary>Names and points.</summary>
    List,
    /// <summary>Each row a bar as long as the player's total; this round's points are its lighter end.</summary>
    Bars,
}

/// <summary>A count the setup screen offers as chips ("10 · 20 · 30"), and the one picked at first.</summary>
public sealed record CountChoice(ImmutableArray<int> Options, int Default)
{
    public const int MaxOptions = 6;
}

/// <summary>
/// Numbers the admin can change in the admin panel without a release: how big games are and how much the AI writes.
/// Every value has a default here, so a value missing from the stored JSON (a setting added later) keeps it.
/// </summary>
public sealed record GameConfig
{
    // Everyone, every game.
    /// <summary>Players one online room takes.</summary>
    public int MaxPlayers { get; init; } = 12;
    /// <summary>"Our topics": cards the AI writes for a game.</summary>
    public int TopicCards { get; init; } = 20;
    /// <summary>"Our topics": topics offered to each player.</summary>
    public int TopicOffer { get; init; } = 10;
    /// <summary>"Our topics": topics each player may pick.</summary>
    public int TopicPicks { get; init; } = 3;
    /// <summary>"Everyone's decks": cards taken from each player's deck.</summary>
    public int CardsFromEachDeck { get; init; } = 10;
    /// <summary>AI writing (cards, decks, stories) for the whole site per day.</summary>
    public int AiPerDay { get; init; } = 100;
    /// <summary>AI writing per visitor per day, so one person cannot use up the day.</summary>
    public int AiPerVisitor { get; init; } = 10;

    /// <summary>How score lists look in every scored game.</summary>
    public ScoreStyle Scoreboard { get; init; } = ScoreStyle.Bars;
    /// <summary>At the end of a game, a chart of everyone's total round by round, in place of the score list.</summary>
    public bool RaceChart { get; init; } = true;

    // Per game: the counts the setup screen offers.
    public CountChoice QuestionsCards { get; init; } = new([10, 20, 30], 20);
    public CountChoice GuessCards { get; init; } = new([10, 20, 30], 20);
    public CountChoice NeverCards { get; init; } = new([10, 20, 30], 20);
    public CountChoice HandoffCards { get; init; } = new([10, 20, 30], 20);
    public CountChoice MeYouCards { get; init; } = new([10, 20, 30], 20);
    public CountChoice OddRounds { get; init; } = new([3, 5, 8], 5);
    public CountChoice MatchRounds { get; init; } = new([5, 8, 12], 8);
    public CountChoice HigherTraits { get; init; } = new([3, 5, 7], 5);
    /// <summary>"How you see me": how many times each player is the one on the scale.</summary>
    public CountChoice MirrorLaps { get; init; } = new([5, 10, 15], 5);
    public CountChoice AuctionLots { get; init; } = new([6, 10, 15], 10);
    public CountChoice ClosestCards { get; init; } = new([20, 25, 30], 20);
    /// <summary>"Our pick": cards dealt, and how many of them each partner keeps.</summary>
    public int PickDeal { get; init; } = 20;
    public int PickKeep { get; init; } = 10;

    /// <summary>What is wrong with these settings, in plain words; empty when they can be saved.</summary>
    public IEnumerable<string> Problems()
    {
        static IEnumerable<string> Range(string name, int value, int min, int max)
        {
            if (value < min || value > max) yield return $"{name} must be from {min} to {max}.";
        }
        static IEnumerable<string> Choice(string name, CountChoice? choice, int min, int max)
        {
            if (choice is null || choice.Options.IsDefaultOrEmpty) { yield return $"{name}: give at least one option."; yield break; }
            if (choice.Options.Length > CountChoice.MaxOptions) yield return $"{name}: at most {CountChoice.MaxOptions} options.";
            if (choice.Options.Any(o => o < min || o > max)) yield return $"{name}: options must be from {min} to {max}.";
            if (!choice.Options.Contains(choice.Default)) yield return $"{name}: the default must be one of the options.";
        }
        return [
            .. (Enum.IsDefined(Scoreboard) ? [] : new[] { "Pick a score list style." }),
            .. Range("Players per room", MaxPlayers, 2, 20),
            .. Range("Cards the AI writes", TopicCards, 5, 60),
            .. Range("Topics offered", TopicOffer, 3, 20),
            .. Range("Topics each player picks", TopicPicks, 1, 5),
            .. Range("Cards from each deck", CardsFromEachDeck, 1, 50),
            .. Range("AI writing per day", AiPerDay, 0, 10000),
            .. Range("AI writing per visitor", AiPerVisitor, 0, 1000),
            .. Choice("Questions cards", QuestionsCards, 1, 100),
            .. Choice("Guess the answer cards", GuessCards, 1, 100),
            .. Choice("Never have I ever cards", NeverCards, 1, 100),
            .. Choice("Give it to… cards", HandoffCards, 1, 100),
            .. Choice("Me or you cards", MeYouCards, 1, 100),
            .. Choice("Odd question rounds", OddRounds, 1, 30),
            .. Choice("Same wavelength rounds", MatchRounds, 1, 30),
            .. Choice("Higher or lower traits", HigherTraits, 1, 10),
            .. Choice("How you see me turns", MirrorLaps, 1, 15),
            .. Choice("Life auction lots", AuctionLots, 1, 30),
            .. Choice("Closest wins cards", ClosestCards, 1, 40),
            .. Range("Our pick: cards dealt", PickDeal, 4, 40),
            .. Range("Our pick: cards kept", PickKeep, 2, PickDeal - 1),
        ];
    }
}
