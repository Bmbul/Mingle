using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Mingle.Contracts;

/// <summary>How a player's circle and profile look: what they bought and put on. Null parts are the plain look.</summary>
/// <param name="Icon">Shown in the circle instead of the first letter of the name: one of <see cref="ShopArt.Icons"/>, or an emoji.</param>
/// <param name="Color">The circle's colour, <c>#RRGGBB</c>.</param>
/// <param name="Frame">A ring around the circle, one of <see cref="ShopRules.Frames"/>.</param>
/// <param name="Background">The top of the profile: two colours, <c>#RRGGBB #RRGGBB</c>.</param>
public sealed record Look(string? Icon = null, string? Color = null, string? Frame = null, string? Background = null)
{
    public static readonly Look None = new();
}

/// <summary>A thing to buy with coins.</summary>
/// <param name="Rarity">0 common (grey), 1 uncommon (green), 2 rare (blue), 3 epic (purple), 4 legendary (pink), 5 mythic (gold).</param>
/// <param name="Soon">Coming soon: only its shape shows, and it cannot be bought yet.</param>
public sealed record ShopItemInfo(string Id, string Kind, string Value, int Price, bool Owned, int Rarity = 0, bool Soon = false);

/// <summary>A weekly prize deck a player did not get, for coins.</summary>
public sealed record ShopDeck(PrizeDeck Deck, int Price, bool Owned);

/// <summary>Coins for a place on last week's board of games.</summary>
/// <param name="Week">That week's Monday.</param>
public sealed record WeekPrize(DateOnly Week, int Place, int Coins);

/// <param name="LastWeek">Coins this player got for last week's board, if any.</param>
public sealed record ShopState(int Coins, Look Look, List<ShopItemInfo> Items, List<ShopDeck> Decks, WeekPrize? LastWeek);

/// <summary>Buy a shop item or a prize deck, by its id.</summary>
public sealed record BuyBody(string Id);

/// <summary>Put on an owned item of a kind, or take that kind off with a null id.</summary>
public sealed record WearBody(string Kind, string? Id);

/// <summary>What gives coins, and what prize decks cost. The admin can change every number.</summary>
public sealed record CoinSettings
{
    /// <summary>For a finished game that gave XP: anything from this to <see cref="GameTo"/>, so it is not always the same.</summary>
    public int Game { get; set; } = 3;
    public int GameTo { get; set; } = 5;
    /// <summary>For answering the daily question, from this to <see cref="DailyTo"/>.</summary>
    public int Daily { get; set; } = 12;
    public int DailyTo { get; set; } = 15;
    /// <summary>For the first places on last week's board of games, the first place first.</summary>
    public ImmutableArray<int> Week { get; set; } = [200, 150, 100, 75, 50, 40, 30, 20, 15, 10];
    /// <summary>For reaching a badge's first level, its second and its third; paid once per level.</summary>
    public ImmutableArray<int> Badge { get; set; } = [50, 100, 200];

    public int RollGame(Random random) => random.Next(Game, Math.Max(Game, GameTo) + 1);

    public int RollDaily(Random random) => random.Next(Daily, Math.Max(Daily, DailyTo) + 1);

    /// <summary>A prize deck in the shop.</summary>
    public int Deck { get; set; } = 500;
}

public static partial class ShopRules
{
    public const string Icon = "icon", Color = "color", Frame = "frame", Background = "background";

    public static readonly ImmutableArray<string> Kinds = [Icon, Color, Frame, Background];

    /// <summary>How rare an item is, by its number: the names the app's texts and styles use.</summary>
    public static readonly ImmutableArray<string> Rarities = ["common", "uncommon", "rare", "epic", "legendary", "mythic"];

    /// <summary>The rings the app knows how to draw; a frame item is one of them.</summary>
    public static readonly ImmutableArray<string> Frames = ["gold", "fire", "ice", "rainbow", "neon", "leaf", "pink", "night", "ocean", "candy", "mint", "tricolor", "galaxy", "holo"];

    /// <summary>Whether an item's value is right for its kind; values end up in styles, so only these shapes pass.</summary>
    public static bool Valid(string kind, string? value) => value is not null && kind switch
    {
        Icon => ShopArt.Icons.ContainsKey(value) || value.Length is > 0 and <= 16 && !value.Any(c => char.IsAsciiLetterOrDigit(c) || c is '<' or '>' or '&' or '"' or '\'' || char.IsWhiteSpace(c)),
        Color => HexColor().IsMatch(value),
        Frame => Frames.Contains(value),
        Background => value.Split(' ') is [var a, var b] && HexColor().IsMatch(a) && HexColor().IsMatch(b),
        _ => false,
    };

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}

/// <summary>Compile-time JSON for the shop; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ShopState))]
[JsonSerializable(typeof(BuyBody))]
[JsonSerializable(typeof(WearBody))]
[JsonSerializable(typeof(Look))]
public sealed partial class ShopJsonContext : JsonSerializerContext;
