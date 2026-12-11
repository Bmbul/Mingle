namespace Mingle.Client.Services;

/// <summary>The team games' colours, by team index: the games' sky, pink, green and yellow.</summary>
public static class TeamColors
{
    private static readonly string[] Colors = ["#4CC9F0", "#FF6FB5", "#3DDC97", "#FFD23F"];

    public static string Of(int team) => Colors[team % Colors.Length];

    // A person's colours: the team colours plus violet (no coral, which marks requests and the accent).
    private static readonly string[] People = [.. Colors, "#A78BFA"];

    /// <summary>A person's own colour, the same on every phone (string.GetHashCode differs between runs).</summary>
    public static string ForName(string username)
    {
        var hash = 0u;
        foreach (var c in username.ToLowerInvariant()) hash = unchecked(hash * 31 + c);
        return People[hash % (uint)People.Length];
    }
}
