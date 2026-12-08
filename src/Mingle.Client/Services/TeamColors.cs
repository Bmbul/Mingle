namespace Mingle.Client.Services;

/// <summary>The team games' colours, by team index: the games' sky, pink, green and yellow.</summary>
public static class TeamColors
{
    private static readonly string[] Colors = ["#4CC9F0", "#FF6FB5", "#3DDC97", "#FFD23F"];

    public static string Of(int team) => Colors[team % Colors.Length];
}
