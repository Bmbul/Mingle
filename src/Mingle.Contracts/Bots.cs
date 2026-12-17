using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Contracts;

/// <summary>How well a bot plays; only the bots of <see cref="BotRules.Games"/> differ.</summary>
public enum BotLevel { Easy, Medium, Hard }

public static class BotRules
{
    /// <summary>The games where bots think, so a host may add them, and the most players of each.</summary>
    public static readonly ImmutableDictionary<string, int> Games = new Dictionary<string, int>
    {
        ["conquest"] = ConquestGame.MaxPlayers,
        ["floor"] = LastStandingGame.MaxPlayers,
        ["bridge"] = LastStandingGame.MaxPlayers,
        ["light"] = LastStandingGame.MaxPlayers,
        ["doors"] = LastStandingGame.MaxPlayers,
        ["five"] = FiveGame.Players,
    }.ToImmutableDictionary();

    /// <summary>The seats a host's bots may fill up to; 0 in the other games.</summary>
    public static int Seats(RoomSettings room) => Math.Min(room.Couple ? 2 : int.MaxValue, Games.GetValueOrDefault(room.GameId()));
}

/// <summary>What a game of one person with bots gives, in percent of the usual XP and coins; the average of the bots in the room.</summary>
public sealed record BotRewards
{
    public int Easy { get; set; } = 10;
    public int Medium { get; set; } = 20;
    public int Hard { get; set; } = 30;

    /// <summary>100 without bots.</summary>
    public int Percent(IEnumerable<BotLevel> bots) =>
        (int)Math.Round(bots.Select(b => b switch { BotLevel.Easy => Easy, BotLevel.Hard => Hard, _ => Medium }).DefaultIfEmpty(100).Average());
}
