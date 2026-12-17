namespace Mingle.Client.Services;

/// <summary>
/// What kind of evening a game is, so a new player knows what they are about to play. Know: talking and getting to know
/// each other. Who: someone hides something. Words: one phone only. Its card says it (<c>GameType_Know</c>…), and the
/// games screen can show one type alone.
/// </summary>
public enum GameType { Quick, Quiz, Know, Think, Who, Words }

/// <summary>
/// A game as the home and games screens show it: its tile colour and icon, how many players it needs, and whether
/// it plays on one phone, online, or both. <see cref="Id"/> is the game id the setup page takes (<c>setup?game=…</c>).
/// </summary>
/// <param name="NameKey">Text key of the game's name.</param>
public sealed record GameInfo(string Id, string NameKey, string Icon, GameType Type, string Players, bool Phone, bool Online)
{
    /// <summary>The tile's colour, the same for every game of its type; tile text is dark on every one of them.</summary>
    public string Color => GameCatalog.ColorOf(Type);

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

    /// <summary>The tile colours in turn, one for each <see cref="GameType"/>, and for lists whose items have no colour of their own (decks in setup).</summary>
    public static readonly IReadOnlyList<string> Palette = [Green, Yellow, Pink, Sky, Violet, Coral];

    /// <summary>The tile colour of a type of game.</summary>
    public static string ColorOf(GameType type) => Palette[(int)type];

    /// <summary>The icon that stands for a type of game.</summary>
    public static string IconOf(GameType type) => type switch
    {
        GameType.Quick => "bolt",
        GameType.Quiz => "quiz",
        GameType.Know => "heart",
        GameType.Think => "idea",
        GameType.Who => "search",
        _ => "speaker",
    };

    /// <summary>Every game, in the order the games screen lists them.</summary>
    public static readonly IReadOnlyList<GameInfo> All =
    [
        new("questions", "Setup_Questions", "chat", GameType.Know, "2+", Phone: true, Online: true),
        new("closest", "Closest_Game", "hash", GameType.Quiz, "2+", Phone: true, Online: true),
        new("never", "Never_Game", "flame", GameType.Know, "2+", Phone: true, Online: true),
        new("blitz", "Setup_Blitz", "bolt", GameType.Quick, "2+", Phone: true, Online: false),
        new("guess", "Guess_Game", "target", GameType.Know, "2+", Phone: true, Online: true),
        new("handoff", "Setup_Handoff", "secret", GameType.Know, "3+", Phone: true, Online: false),
        new("odd", "Odd_Game", "eye", GameType.Who, "3+", Phone: true, Online: true),
        new("onetruth", "Facts_OneTruth", "idea", GameType.Know, "2+", Phone: true, Online: true),
        new("whosefact", "Facts_WhoseFact", "people", GameType.Know, "3+", Phone: true, Online: true),
        new("trueorfalse", "Facts_TrueOrFalse", "check", GameType.Know, "2+", Phone: true, Online: true),
        new("stories", "Setup_Stories", "book", GameType.Words, "2+", Phone: true, Online: false),
        new("match", "Match_Game", "layers", GameType.Know, "3+", Phone: false, Online: true),
        new("mirror", "Mirror_Game", "scale", GameType.Know, "2+", Phone: false, Online: true),
        new("auction", "Auction_Game", "coin", GameType.Know, "2+", Phone: false, Online: true),
        new("higher", "Higher_Game", "updown", GameType.Know, "2+", Phone: false, Online: true),
        new("meyou", "MeYou_Game", "heart", GameType.Know, "2", Phone: false, Online: true),
        new("pick", "Pick_Game", "trophy", GameType.Know, "2", Phone: false, Online: true),
        new("code", "Code_Game", "lock", GameType.Think, "2", Phone: false, Online: true),
        new("map", "Map_Game", "flag", GameType.Quiz, "2+", Phone: false, Online: true),
        new("sabotage", "Sabotage_Game", "bomb", GameType.Quiz, "2+", Phone: false, Online: true),
        new("tunnels", "Tunnels_Game", "door", GameType.Who, "4+", Phone: false, Online: true),
        new("conquest", "Conquest_Game", "castle", GameType.Think, "2–6", Phone: false, Online: true),
        new("floor", "Floor_Game", "grid", GameType.Quick, "2–10", Phone: false, Online: true),
        new("bridge", "Bridge_Game", "bridge", GameType.Quick, "2–10", Phone: false, Online: true),
        new("light", "Light_Game", "light", GameType.Quick, "2–10", Phone: false, Online: true),
        new("five", "Five_Game", "five", GameType.Think, "2", Phone: false, Online: true),
        new("doors", "Doors_Game", "doors", GameType.Quick, "2–10", Phone: false, Online: true),
        new("pieces", "Pieces_Game", "puzzle", GameType.Quiz, "2+", Phone: false, Online: true),
        new("defuse", "Defuse_Game", "timer", GameType.Think, "2+", Phone: false, Online: true),
        new("have", "Have_Game", "qcard", GameType.Think, "2+", Phone: false, Online: true),
        new("top", "Top_Game", "ranked", GameType.Quiz, "2+", Phone: false, Online: true),
        new("spy", "Spy_Game", "spy", GameType.Who, "3+", Phone: true, Online: true),
        new("mafia", "Mafia_Game", "moon", GameType.Who, "6+", Phone: true, Online: true),
        new("alias", "Alias_Game", "speaker", GameType.Words, "2+", Phone: true, Online: false),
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
    // games on top. Each list has the best first; Mixed puts them on the screen.
    private static readonly string[] CouplePhone = ["questions", "guess", "alias", "never", "closest", "blitz", "onetruth", "trueorfalse", "stories"];
    private static readonly string[] CoupleOnline = ["top", "five", "have", "defuse", "code", "meyou", "pick", "conquest", "doors", "light", "floor", "bridge", "pieces", "map", "sabotage", "questions", "guess", "higher", "mirror", "never", "closest", "auction", "onetruth", "trueorfalse"];
    private static readonly string[] GroupPhone =
        ["alias", "spy", "mafia", "handoff", "odd", "whosefact", "never", "closest", "blitz", "questions", "guess", "onetruth", "trueorfalse", "stories"];
    private static readonly string[] GroupOnline =
        ["top", "spy", "mafia", "five", "have", "defuse", "tunnels", "conquest", "doors", "light", "floor", "bridge", "pieces", "map", "sabotage", "match", "odd", "whosefact", "higher", "never", "closest", "mirror", "auction", "questions", "guess", "onetruth", "trueorfalse"];

    /// <summary>The games for a couple or a group, on one phone or online, best first.</summary>
    public static IEnumerable<GameInfo> For(bool online, bool couple) =>
        (couple ? online ? CoupleOnline : CouplePhone : online ? GroupOnline : GroupPhone).Select(id => Find(id)!).Where(g => g.Plays(online));

    /// <summary>
    /// The games spread so the types, and with them the colours, change all the way: the best of each type comes first,
    /// and in two lines (or two columns) no tile has its own colour next to it while that can be helped. The order is
    /// always the same, so a game stays where a player found it.
    /// </summary>
    public static IReadOnlyList<GameInfo> Mixed(this IEnumerable<GameInfo> games)
    {
        var left = games.GroupBy(g => g.Type).SelectMany(type => type.Select((g, i) => (Game: g, At: (double)i / type.Count())))
            .OrderBy(x => x.At).Select(x => x.Game).ToList();
        List<GameInfo> mixed = [];
        while (left.Count > 0)
        {
            var n = mixed.Count;
            var free = left.Where(g => (n % 2 == 0 || mixed[n - 1].Type != g.Type) && (n < 2 || mixed[n - 2].Type != g.Type)).ToList();
            // A type that is half of what is left has to go now, or it would fill the end of the list.
            var next = free.Find(g => left.Count(o => o.Type == g.Type) * 2 >= left.Count) ?? free.FirstOrDefault() ?? left[0];
            mixed.Add(next);
            left.Remove(next);
        }
        return mixed;
    }

    /// <summary>The <c>who</c> query value: "couple" or "group".</summary>
    public static bool IsCouple(string? who) => who == "couple";

    /// <summary>Whether the game can be played this way.</summary>
    public static bool Plays(this GameInfo game, bool online) => online ? game.Online : game.Phone;
}
