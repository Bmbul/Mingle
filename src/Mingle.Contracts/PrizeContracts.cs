using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>A deck to win: its name in each language and its game (a deck style).</summary>
public sealed record PrizeDeck(string Id, Dictionary<string, string> Names, string Style);

/// <summary>The weekly prize as one player sees it.</summary>
/// <param name="Days">Days of this week on which the player finished a game, at most <paramref name="Need"/>; null for a guest.</param>
/// <param name="Ready">Enough days played: choose a deck.</param>
/// <param name="Chosen">The deck already chosen from this pair.</param>
/// <param name="Next">When the next pair starts, if one is planned.</param>
public sealed record PrizeState(string PairId, List<PrizeDeck> Decks, int Need, int? Days, bool Ready, string? Chosen, DateOnly? Next);

public sealed record PrizeChoiceBody(string PairId, string DeckId);

public static class PrizeRules
{
    /// <summary>The Monday of a day's week.</summary>
    public static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Whether some week from <paramref name="from"/> up to <paramref name="until"/> (null: still open) has enough played days.</summary>
    public static bool Earned(IEnumerable<DateOnly> played, DateOnly from, DateOnly? until, int need) =>
        played.Where(d => d >= from && (until is null || d < until)).GroupBy(Monday).Any(week => week.Count() >= need);
}

/// <summary>Compile-time JSON for the weekly prize; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PrizeState))]
[JsonSerializable(typeof(PrizeChoiceBody))]
[JsonSerializable(typeof(List<string>))]
public sealed partial class PrizeJsonContext : JsonSerializerContext;
