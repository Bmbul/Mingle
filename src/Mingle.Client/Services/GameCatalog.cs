namespace Mingle.Client.Services;

/// <summary>
/// A game as the home and games screens show it: its tile colour and icon, how many players it needs, and whether
/// it plays on one phone, online, or both. <see cref="Id"/> is the game id the setup page takes (<c>setup?game=…</c>).
/// </summary>
/// <param name="NameKey">Text key of the game's name.</param>
/// <param name="Color">The tile's colour; tile text is dark on every one of them.</param>
public sealed record GameInfo(string Id, string NameKey, string Icon, string Color, string Players, bool Phone, bool Online)
{
    /// <summary>Text key of the one-line description on the tile.</summary>
    public string LineKey => $"Tile_{Id}";

    private static readonly System.Resources.ResourceManager English = new(typeof(Mingle.Client.Resources.Strings));

    /// <summary>For the admin panel, which is in English whatever language the app is in.</summary>
    public string EnglishName => English.GetString(NameKey, System.Globalization.CultureInfo.InvariantCulture) ?? Id;

    /// <summary>The description for a couple or a group: a few games read differently for two.</summary>
    public string LineFor(bool couple) => couple && GameCatalog.CoupleLines.Contains(Id) ? $"Tile_{Id}_couple" : LineKey;
}

public static class GameCatalog
{
    private const string Green = "#3DDC97", Yellow = "#FFD23F", Pink = "#FF6FB5", Sky = "#4CC9F0", Violet = "#A78BFA", Coral = "#FF7A59";

    /// <summary>The tile colours in turn, for lists whose items have no colour of their own (decks in setup).</summary>
    public static readonly IReadOnlyList<string> Palette = [Green, Yellow, Pink, Sky, Violet, Coral];

    /// <summary>Every game, in the order the games screen lists them.</summary>
    public static readonly IReadOnlyList<GameInfo> All =
    [
        new("questions", "Setup_Questions", "chat", Green, "2+", Phone: true, Online: true),
        new("closest", "Closest_Game", "hash", Yellow, "2+", Phone: true, Online: true),
        new("never", "Never_Game", "flame", Pink, "2+", Phone: true, Online: true),
        new("blitz", "Setup_Blitz", "bolt", Sky, "2+", Phone: true, Online: false),
        new("guess", "Guess_Game", "target", Violet, "2+", Phone: true, Online: true),
        new("handoff", "Setup_Handoff", "secret", Coral, "3+", Phone: true, Online: false),
        new("odd", "Odd_Game", "eye", Green, "3+", Phone: true, Online: true),
        new("onetruth", "Facts_OneTruth", "idea", Yellow, "2+", Phone: true, Online: true),
        new("whosefact", "Facts_WhoseFact", "people", Violet, "3+", Phone: true, Online: true),
        new("trueorfalse", "Facts_TrueOrFalse", "check", Sky, "2+", Phone: true, Online: true),
        new("stories", "Setup_Stories", "book", Violet, "2+", Phone: true, Online: false),
        new("match", "Match_Game", "layers", Sky, "3+", Phone: false, Online: true),
        new("mirror", "Mirror_Game", "scale", Violet, "2+", Phone: false, Online: true),
        new("auction", "Auction_Game", "coin", Coral, "2+", Phone: false, Online: true),
        new("higher", "Higher_Game", "updown", Yellow, "2+", Phone: false, Online: true),
        new("meyou", "MeYou_Game", "heart", Pink, "2", Phone: false, Online: true),
        new("pick", "Pick_Game", "trophy", Green, "2", Phone: false, Online: true),
        new("code", "Code_Game", "lock", Violet, "2", Phone: false, Online: true),
        new("map", "Map_Game", "flag", Coral, "2+", Phone: false, Online: true),
        new("sabotage", "Sabotage_Game", "bomb", Pink, "2+", Phone: false, Online: true),
        new("tunnels", "Tunnels_Game", "door", Violet, "4+", Phone: false, Online: true),
        new("conquest", "Conquest_Game", "castle", Sky, "2–6", Phone: false, Online: true),
        new("floor", "Floor_Game", "grid", Yellow, "2–10", Phone: false, Online: true),
        new("bridge", "Bridge_Game", "bridge", Pink, "2–10", Phone: false, Online: true),
        new("pieces", "Pieces_Game", "puzzle", Green, "2+", Phone: false, Online: true),
        new("defuse", "Defuse_Game", "timer", Coral, "2+", Phone: false, Online: true),
        new("have", "Have_Game", "qcard", Pink, "2+", Phone: false, Online: true),
        new("top", "Top_Game", "ranked", Yellow, "2+", Phone: false, Online: true),
        new("spy", "Spy_Game", "spy", Sky, "3+", Phone: true, Online: true),
        new("mafia", "Mafia_Game", "moon", Coral, "6+", Phone: true, Online: true),
        new("alias", "Alias_Game", "speaker", Yellow, "2+", Phone: true, Online: false),
    ];

    public static GameInfo? Find(string? id) => All.FirstOrDefault(g => g.Id == id);

    /// <summary>The games for one phone, or for online rooms.</summary>
    public static IEnumerable<GameInfo> For(bool online) => All.Where(g => online ? g.Online : g.Phone);

    /// <summary>The game a deck is for, so its row wears that game's colour and icon.</summary>
    public static GameInfo ForStyle(Mingle.Engine.DeckStyle style) => Find(style switch
    {
        Mingle.Engine.DeckStyle.Blitz => "blitz",
        Mingle.Engine.DeckStyle.Handoff => "handoff",
        Mingle.Engine.DeckStyle.Facts => "onetruth",
        Mingle.Engine.DeckStyle.Guess => "guess",
        Mingle.Engine.DeckStyle.Odd => "odd",
        Mingle.Engine.DeckStyle.Match => "match",
        Mingle.Engine.DeckStyle.Never => "never",
        Mingle.Engine.DeckStyle.Mirror => "mirror",
        Mingle.Engine.DeckStyle.Auction => "auction",
        Mingle.Engine.DeckStyle.Closest => "closest",
        Mingle.Engine.DeckStyle.Higher => "higher",
        Mingle.Engine.DeckStyle.MeYou => "meyou",
        Mingle.Engine.DeckStyle.Pick => "pick",
        Mingle.Engine.DeckStyle.Code => "code",
        Mingle.Engine.DeckStyle.Quiz => "map",
        Mingle.Engine.DeckStyle.Alias => "alias",
        Mingle.Engine.DeckStyle.Spy => "spy",
        Mingle.Engine.DeckStyle.Pieces => "pieces",
        Mingle.Engine.DeckStyle.Top => "top",
        _ => "questions",
    })!;

    /// <summary>Games whose tile text changes for a couple (<c>Tile_{id}_couple</c>).</summary>
    internal static readonly HashSet<string> CoupleLines = ["defuse", "questions", "guess", "mirror", "auction", "alias"];

    // Who is playing comes first: a couple sees no 3+ games and the best games for two on top; a group sees the party
    // games on top. Each list is in the order its screen shows it.
    private static readonly string[] CouplePhone = ["questions", "guess", "alias", "never", "closest", "blitz", "onetruth", "trueorfalse", "stories"];
    private static readonly string[] CoupleOnline = ["top", "have", "defuse", "code", "meyou", "pick", "conquest", "floor", "bridge", "pieces", "map", "sabotage", "questions", "guess", "higher", "mirror", "never", "closest", "auction", "onetruth", "trueorfalse"];
    private static readonly string[] GroupPhone =
        ["alias", "spy", "mafia", "handoff", "odd", "whosefact", "never", "closest", "blitz", "questions", "guess", "onetruth", "trueorfalse", "stories"];
    private static readonly string[] GroupOnline =
        ["top", "spy", "mafia", "have", "defuse", "tunnels", "conquest", "floor", "bridge", "pieces", "map", "sabotage", "match", "odd", "whosefact", "higher", "never", "closest", "mirror", "auction", "questions", "guess", "onetruth", "trueorfalse"];

    /// <summary>The games for a couple or a group, on one phone or online, best first.</summary>
    public static IEnumerable<GameInfo> For(bool online, bool couple) =>
        (couple ? online ? CoupleOnline : CouplePhone : online ? GroupOnline : GroupPhone).Select(id => Find(id)!).Where(g => g.Plays(online));

    /// <summary>The <c>who</c> query value: "couple" or "group".</summary>
    public static bool IsCouple(string? who) => who == "couple";

    /// <summary>Whether the game can be played this way.</summary>
    public static bool Plays(this GameInfo game, bool online) => online ? game.Online : game.Phone;
}
