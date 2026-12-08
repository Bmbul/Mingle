namespace Mingle.Engine;

/// <summary>What the team games share: splitting the room into teams and the team's answer by majority.</summary>
public static class Teams
{
    public const int Max = 4;

    /// <summary>
    /// Two or three players play alone, one a team; from four on, two a team: 4–5 players make 2 teams, 6–7 make 3,
    /// 8 or more make 4.
    /// </summary>
    public static int DefaultCount(int players) => players <= 3 ? players : Math.Clamp(players / 2, 2, Max);

    /// <summary>Whether <paramref name="count"/> teams (two to four, each with someone on it) fit <paramref name="players"/>.</summary>
    public static bool Fits(int count, int players) => count >= 2 && count <= Max && count <= players;

    /// <summary>Everyone at random into <paramref name="count"/> teams as even as they go.</summary>
    public static List<List<string>> Split(IEnumerable<string> playerIds, int count, Random random)
    {
        var order = playerIds.OrderBy(_ => random.Next()).ToList();
        var teams = Enumerable.Range(0, count).Select(_ => new List<string>()).ToList();
        for (var i = 0; i < order.Count; i++) teams[i % count].Add(order[i]);
        return teams;
    }

    /// <summary>What most of the team picked; null for a tie or no answer.</summary>
    public static int? Majority(IEnumerable<int> votes)
    {
        var counts = votes.GroupBy(v => v).Select(g => (Option: g.Key, Count: g.Count())).OrderByDescending(g => g.Count).ToList();
        if (counts.Count == 0 || (counts.Count > 1 && counts[0].Count == counts[1].Count)) return null;
        return counts[0].Option;
    }
}
