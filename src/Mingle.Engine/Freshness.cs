namespace Mingle.Engine;

/// <summary>How many of the players at the table have played a card, and when one of them last did.</summary>
public readonly record struct CardSeen(int By, DateTimeOffset Last);

/// <summary>
/// The table's card history, for picking cards they have not played: cards nobody at the table has played come
/// first, then cards played by fewer of them, then cards played longest ago. Within a rank the order stays random.
/// </summary>
public sealed class CardFreshness(IReadOnlyDictionary<string, CardSeen> seen)
{
    public static readonly CardFreshness None = new(new Dictionary<string, CardSeen>());

    public int Count => seen.Count;

    /// <summary>This history and the cards a room has <paramref name="shown"/>, which its guests saw too.</summary>
    public CardFreshness With(IReadOnlyDictionary<string, DateTimeOffset> shown, int guests)
    {
        var all = new Dictionary<string, CardSeen>(seen);
        foreach (var (id, at) in shown)
        {
            var known = all.GetValueOrDefault(id);
            all[id] = new CardSeen(known.By + guests, known.Last > at ? known.Last : at);
        }
        return new CardFreshness(all);
    }

    /// <summary>Smaller is fresher.</summary>
    public (int By, long Last) Rank(Card card) => Rank(card.Id);

    public (int By, long Last) Rank(string id) => seen.TryGetValue(id, out var s) ? (s.By, s.Last.UtcTicks) : (0, 0L);

    public bool Seen(Card card) => seen.ContainsKey(card.Id);
}

/// <summary>A game that knows which cards it has shown (the current one too), for the players' history.</summary>
public interface IPlaysCards
{
    IEnumerable<string> PlayedCardIds { get; }
}

public static class FreshnessExtensions
{
    /// <summary>Shuffled, freshest first. Without a history this is the plain shuffle the games always used.</summary>
    public static IOrderedEnumerable<Card> Freshest(this IEnumerable<Card> cards, CardFreshness? fresh, Random random) =>
        fresh is null || fresh.Count == 0
            ? cards.OrderBy(_ => random.Next())
            : cards.OrderBy(fresh.Rank).ThenBy(_ => random.Next());
}
