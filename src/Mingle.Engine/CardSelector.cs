using System.Collections.Immutable;

namespace Mingle.Engine;

public sealed record SelectionContext(
    ImmutableArray<Card> Pool,
    IReadOnlySet<string> PlayedIds,
    int CardNumber,
    GameSettings Settings,
    int Seed,
    CardFreshness? Fresh = null);

public interface ICardSelector
{
    /// <summary>Picks the next card, or null when no unplayed card is left.</summary>
    Card? Pick(SelectionContext context);
}

/// <summary>
/// Deals by the game's <see cref="CardOrder"/>. Light to deep: ramps toward the deepest allowed
/// depth over the game, choosing at random among unplayed cards at the target depth. Shuffled:
/// any unplayed card. Deterministic for a given seed and card number.
/// </summary>
public sealed class CardSelector : ICardSelector
{
    public static CardSelector Instance { get; } = new();

    public Card? Pick(SelectionContext context)
    {
        var remaining = context.Pool
            .Where(c => !context.PlayedIds.Contains(c.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .ToList();
        if (remaining.Count == 0) return null;

        var candidates = remaining;
        if (context.Settings.Order == CardOrder.LightToDeep)
        {
            var target = TargetDepth(context.CardNumber, context.Settings);
            var bestDistance = remaining.Min(c => Distance(c.Depth, target));
            candidates = [.. remaining.Where(c => Distance(c.Depth, target) == bestDistance)];
        }
        // Among them, the ones the table has played least (and longest ago).
        if (context.Fresh is { Count: > 0 } fresh)
        {
            var best = candidates.Min(fresh.Rank);
            candidates = [.. candidates.Where(c => fresh.Rank(c) == best)];
        }

        var random = new Random(unchecked(context.Seed * 397 ^ context.CardNumber));
        return candidates[random.Next(candidates.Count)];
    }

    /// <summary>Splits the game into equal stretches, one per allowed depth, lightest first.</summary>
    public static int TargetDepth(int cardNumber, GameSettings settings)
    {
        var span = settings.MaxDepth - settings.MinDepth;
        if (span <= 0 || settings.CardCount <= 1) return settings.MinDepth;
        var stretch = (int)((cardNumber - 1) * (span + 1) / (double)settings.CardCount);
        return settings.MinDepth + Math.Clamp(stretch, 0, span);
    }

    // Prefer the target depth, then shallower cards over deeper ones at the same distance.
    private static double Distance(int depth, int target) =>
        depth == target ? 0 : depth < target ? target - depth : depth - target + 0.5;
}

/// <summary>The usual dealing, preferring cards the table has not played.</summary>
public sealed class FreshCardSelector(CardFreshness fresh) : ICardSelector
{
    public Card? Pick(SelectionContext context) => CardSelector.Instance.Pick(context with { Fresh = fresh });
}
