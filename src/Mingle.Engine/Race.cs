using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>Everyone's total after one round.</summary>
public sealed record RaceRound(ImmutableArray<int> Totals);

/// <summary>
/// How the scores went, round by round, for the chart on a finish screen. <see cref="PlayerIds"/> is in final order,
/// leader first; each round's <see cref="RaceRound.Totals"/> lines up with it.
/// </summary>
public sealed record ScoreRace(ImmutableArray<string> PlayerIds, ImmutableArray<RaceRound> Rounds)
{
    /// <summary>The race from each round's totals; null before any round was scored.</summary>
    public static ScoreRace? From(IReadOnlyList<IReadOnlyDictionary<string, int>> rounds)
    {
        if (rounds.Count == 0) return null;
        ImmutableArray<string> ids = [.. rounds[^1].OrderByDescending(t => t.Value).Select(t => t.Key)];
        return new(ids, [.. rounds.Select(r => new RaceRound([.. ids.Select(id => r.GetValueOrDefault(id))]))]);
    }
}
