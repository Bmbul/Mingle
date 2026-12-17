using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Contracts;

/// <summary>How the score list looks in every scored game.</summary>
public enum ScoreStyle
{
    /// <summary>Names and points.</summary>
    List,
    /// <summary>Each row a bar as long as the player's total; this round's points are its lighter end.</summary>
    Bars,
}

/// <summary>Whether players can play a game or a deck. Open comes first: anything the admin has not set is open.</summary>
public enum Access
{
    Open,
    /// <summary>Shown with a lock; a player's level opens it.</summary>
    Locked,
    /// <summary>Not shown at all.</summary>
    Hidden,
}

/// <summary>The admin's choice for one game or deck.</summary>
/// <param name="Level">When locked: the level that opens it. 0: nothing opens it yet.</param>
public sealed record ItemAccess(Access State = Access.Open, int Level = 0)
{
    public static readonly ItemAccess Open = new();

    public bool OpenAt(int level) => State == Access.Open || (State == Access.Locked && Level > 0 && level >= Level);
}

/// <summary>A count the setup screen offers as chips ("10 · 20 · 30"), and the one picked at first.</summary>
public sealed record CountChoice(ImmutableArray<int> Options, int Default)
{
    public const int MaxOptions = 6;
}

/// <summary>
/// Numbers the admin can change in the admin panel without a release: how big games are and how much the AI writes.
/// Every value has a default here, so a value missing from the JSON (a setting added later) keeps it. That needs "set":
/// the source-generated reader overwrites "init" properties with null when they are missing.
/// </summary>
public sealed record GameConfig
{
    // Everyone, every game.
    /// <summary>Players one online room takes.</summary>
    public int MaxPlayers { get; set; } = 12;
    /// <summary>"Our topics": cards the AI writes for a game.</summary>
    public int TopicCards { get; set; } = 20;
    /// <summary>"Our topics": topics offered to each player.</summary>
    public int TopicOffer { get; set; } = 10;
    /// <summary>"Our topics": topics each player may pick.</summary>
    public int TopicPicks { get; set; } = 3;
    /// <summary>"Everyone's decks": cards taken from each player's deck.</summary>
    public int CardsFromEachDeck { get; set; } = 10;
    /// <summary>AI writing (cards, decks, stories) for the whole site per day.</summary>
    public int AiPerDay { get; set; } = 100;
    /// <summary>AI writing per visitor per day, so one person cannot use up the day.</summary>
    public int AiPerVisitor { get; set; } = 10;

    /// <summary>How score lists look in every scored game.</summary>
    public ScoreStyle Scoreboard { get; set; } = ScoreStyle.Bars;
    /// <summary>At the end of a game, a chart of everyone's total round by round, in place of the score list.</summary>
    public bool RaceChart { get; set; } = true;

    /// <summary>Who may play each game, by the id the setup page takes ("mafia"). A game not listed is open.</summary>
    public ImmutableDictionary<string, ItemAccess> GameAccess { get; set; } = ImmutableDictionary<string, ItemAccess>.Empty;
    /// <summary>The same for starter decks, by deck id.</summary>
    public ImmutableDictionary<string, ItemAccess> DeckAccess { get; set; } = ImmutableDictionary<string, ItemAccess>.Empty;

    /// <summary>What the server says when a room wants a game its host cannot play.</summary>
    public const string GameOff = "This game is not available now.";

    public ItemAccess Game(string id) => GameAccess.GetValueOrDefault(id) ?? ItemAccess.Open;
    public ItemAccess Deck(string id) => DeckAccess.GetValueOrDefault(id) ?? ItemAccess.Open;

    /// <summary>Whether anyone's level matters for what they can play.</summary>
    public bool AnyLocked() => Features.Levels && GameAccess.Values.Concat(DeckAccess.Values).Any(a => a.State == Access.Locked);

    /// <param name="level">The player's level; 1 without an account.</param>
    public bool CanPlay(string gameId, int level) => Opens(Game(gameId), level);
    public bool CanPlayDeck(string deckId, int level) => Opens(Deck(deckId), level);
    // Without levels, what a level would open is open to everyone; hidden stays hidden.
    private bool Opens(ItemAccess access, int level) => Features.Levels ? access.OpenAt(level) : access.State != Access.Hidden;

    /// <summary>The parts of the app the admin can switch off, and on again later.</summary>
    public Features Features { get; set; } = new();

    /// <summary>What finished games give, and the levels.</summary>
    public XpSettings Xp { get; set; } = new();

    /// <summary>The weekly prize: on how many days of a week a player finishes a game to choose a deck.</summary>
    public int PrizeDays { get; set; } = 3;

    /// <summary>Coins: what gives them and what prize decks cost in the shop.</summary>
    public CoinSettings Coins { get; set; } = new();
    public BotRewards Bots { get; set; } = new();

    // Per game: the counts the setup screen offers.
    public CountChoice QuestionsCards { get; set; } = new([10, 20, 30], 20);
    public CountChoice GuessCards { get; set; } = new([10, 20, 30], 20);
    public CountChoice NeverCards { get; set; } = new([10, 20, 30], 20);
    public CountChoice HandoffCards { get; set; } = new([10, 20, 30], 20);
    public CountChoice MeYouCards { get; set; } = new([10, 20, 30], 20);
    public CountChoice OddRounds { get; set; } = new([3, 5, 8], 5);
    public CountChoice MatchRounds { get; set; } = new([5, 8, 12], 8);
    public CountChoice HigherTraits { get; set; } = new([3, 5, 7], 5);
    /// <summary>"How you see me": how many times each player is the one on the scale.</summary>
    public CountChoice MirrorLaps { get; set; } = new([5, 10, 15], 5);
    public CountChoice AuctionLots { get; set; } = new([6, 10, 15], 10);
    public CountChoice ClosestCards { get; set; } = new([20, 25, 30], 20);
    /// <summary>"Our pick": cards dealt, and how many of them each partner keeps.</summary>
    public int PickDeal { get; set; } = 20;
    public int PickKeep { get; set; } = 10;

    public CountChoice MapTurns { get; set; } = new([4, 6, 8], 6);
    public CountChoice SabotageRounds { get; set; } = new([8, 10, 12], 10);
    public CountChoice TunnelRooms { get; set; } = new([6, 8, 10], 8);
    /// <summary>«Նվաճում»: rounds in a game.</summary>
    public CountChoice ConquestRounds { get; set; } = new([6, 8, 12], 8);
    /// <summary>«Փլվող հատակ»: floors in a game.</summary>
    public CountChoice FloorRounds { get; set; } = new([1, 3, 5], 3);
    /// <summary>«Ապակե կամուրջ»: rounds in a game.</summary>
    public CountChoice BridgeRounds { get; set; } = new([1, 3, 5], 3);
    /// <summary>«Կարմիր լույս, կանաչ լույս»: races in a game.</summary>
    public CountChoice LightRounds { get; set; } = new([3, 5], 3);
    /// <summary>«Երեք դուռ»: rounds in a game.</summary>
    public CountChoice DoorsRounds { get; set; } = new([1, 3, 5], 3);
    /// <summary>«Խաչիկ-նոլիկ»: rounds in a game.</summary>
    public CountChoice FiveRounds { get; set; } = new([1, 3, 5], 3);
    public CountChoice PieceRounds { get; set; } = new([4, 6, 8], 6);
    public CountChoice DefuseBombs { get; set; } = new([1, 3, 5], 3);
    public CountChoice HaveBoards { get; set; } = new([1, 3, 5], 3);
    public CountChoice TopRounds { get; set; } = new([4, 6, 8], 6);
    /// <summary>Alias: points to win.</summary>
    public CountChoice AliasTargets { get; set; } = new([20, 30, 50], 30);
    /// <summary>Alias on your forehead: turns for each player.</summary>
    public CountChoice AliasTurns { get; set; } = new([1, 2, 3], 2);
    /// <summary>Mafia: seconds for a speech.</summary>
    public CountChoice MafiaSpeech { get; set; } = new([30, 45, 60], 30);

    // The rest of those games' numbers; their counts come from the setup screen, not from here.
    public MapSettings Map { get; set; } = new();
    public SabotageSettings Sabotage { get; set; } = new(Prices: new());
    public TunnelSettings Tunnels { get; set; } = new();
    public PieceSettings Pieces { get; set; } = new();
    public DefuseSettings Defuse { get; set; } = new();
    public HaveSettings Have { get; set; } = new();
    public TopSettings Top { get; set; } = new(Points: new());
    public SpySettings Spy { get; set; } = new(Twists: new());
    public AliasSettings Alias { get; set; } = new();
    public MafiaSettings Mafia { get; set; } = new();
    public ConquestSettings Conquest { get; set; } = new();
    public FloorSettings Floor { get; set; } = new();
    public BridgeSettings Bridge { get; set; } = new();
    public LightSettings Light { get; set; } = new();
    public DoorsSettings Doors { get; set; } = new();
    public FiveSettings Five { get; set; } = new();

    /// <summary>A room's settings with the admin's numbers in them: the players choose only what setup offers.</summary>
    public RoomSettings Apply(RoomSettings room) => room with
    {
        Map = room.Map is { } map ? map with { Seconds = Map.Seconds } : null,
        Sabotage = room.Sabotage is { } sabotage ? Sabotage with { Rounds = sabotage.Rounds } : null,
        Tunnels = room.Tunnels is { } tunnels ? Tunnels with { Rooms = tunnels.Rooms } : null,
        Pieces = room.Pieces is { } pieces ? Pieces with { Rounds = pieces.Rounds } : null,
        Defuse = room.Defuse is { } defuse ? Defuse with { Bombs = defuse.Bombs } : null,
        Have = room.Have is { } have ? Have with { Boards = have.Boards } : null,
        Top = room.Top is { } top ? Top with { Rounds = top.Rounds } : null,
        Spy = room.Spy is { } spy ? Spy with { WithTwists = spy.WithTwists } : null,
        Mafia = room.Mafia is { } mafia ? Mafia with { SpeechSeconds = mafia.SpeechSeconds } : null,
        Floor = room.Floor is { } floor ? Floor with { Floors = floor.Floors } : null,
        Bridge = room.Bridge is { } bridge ? Bridge with { Rounds = bridge.Rounds } : null,
        Light = room.Light is { } light ? Light with { Rounds = light.Rounds } : null,
        Doors = room.Doors is { } doors ? Doors with { Rounds = doors.Rounds } : null,
        Five = room.Five is { } five ? Five with { Rounds = five.Rounds } : null,
        Conquest = room.Conquest is { } conquest ? Conquest with
        {
            Rounds = conquest.Rounds,
            Map = Features.ConquestMaps ? ConquestBoard.Get(conquest.Map).Id : ConquestBoard.WorldId,
        } : null,
    };

    /// <summary>What is wrong with these settings, in plain words; empty when they can be saved.</summary>
    public IEnumerable<string> Problems()
    {
        static IEnumerable<string> Range(string name, int value, int min, int max)
        {
            if (value < min || value > max) yield return $"{name} must be from {min} to {max}.";
        }
        static IEnumerable<string> Choice(string name, CountChoice? choice, int min, int max)
        {
            if (choice is null || choice.Options.IsDefaultOrEmpty) { yield return $"{name}: give at least one option."; yield break; }
            if (choice.Options.Length > CountChoice.MaxOptions) yield return $"{name}: at most {CountChoice.MaxOptions} options.";
            if (choice.Options.Any(o => o < min || o > max)) yield return $"{name}: options must be from {min} to {max}.";
            if (!choice.Options.Contains(choice.Default)) yield return $"{name}: the default must be one of the options.";
        }
        return [
            .. (Enum.IsDefined(Scoreboard) ? [] : new[] { "Pick a score list style." }),
            .. (GameAccess.Values.Concat(DeckAccess.Values).All(a => a is not null && Enum.IsDefined(a.State)) ? [] : new[] { "Pick open, locked or hidden." }),
            .. GameAccess.Concat(DeckAccess).Where(a => a.Value is not null).SelectMany(a => Range($"Level for {a.Key}", a.Value.Level, 0, 100)),
            .. Range("XP for finishing a game", Xp.Finish, 1, 1000),
            .. Range("XP for winning", Xp.Win, 0, 1000),
            .. Range("XP for the first game of the day", Xp.FirstToday, 0, 1000),
            .. Range("XP for the daily question", Xp.Daily, 0, 1000),
            .. Range("XP: more for each next daily question", Xp.DailyStep, 0, 1000),
            .. Range("XP for the seventh daily question", Xp.DailyLast, 0, 1000),
            .. Range("XP: how much it varies", Xp.Vary, 0, 50),
            .. Range("One-phone games a day with XP", Xp.PhonePerDay, 0, 100),
            .. Range("XP for level 2", Xp.LevelTwo, 10, 10000),
            .. Range("XP: extra for each next level", Xp.LevelStep, 0, 10000),
            .. Range("Days for the weekly prize", PrizeDays, 1, 7),
            .. Range("Coins for a game, from", Coins.Game, 0, 10000),
            .. Range("Coins for a game, to", Coins.GameTo, Coins.Game, 10000),
            .. Range("Coins for the daily question, from", Coins.Daily, 0, 10000),
            .. Range("Coins for the daily question, to", Coins.DailyTo, Coins.Daily, 10000),
            .. Range("Coins for a prize deck", Coins.Deck, 0, 100000),
            .. (Coins.Badge.IsDefault || Coins.Badge.Length > 5 || Coins.Badge.Any(c => c < 0 || c > 100000) ? new[] { "Badge coins: up to 5 levels, 0 to 100000 each." } : []),
            .. (Coins.Week.IsDefault || Coins.Week.Length > 20 || Coins.Week.Any(c => c < 0 || c > 100000) ? new[] { "Weekly board coins: up to 20 places, 0 to 100000 each." } : []),
            .. Range("XP and coins with an easy bot, percent", Bots.Easy, 0, 100),
            .. Range("XP and coins with a medium bot, percent", Bots.Medium, 0, 100),
            .. Range("XP and coins with a hard bot, percent", Bots.Hard, 0, 100),
            .. Range("Players per room", MaxPlayers, 2, 20),
            .. Range("Cards the AI writes", TopicCards, 5, 60),
            .. Range("Topics offered", TopicOffer, 3, 20),
            .. Range("Topics each player picks", TopicPicks, 1, 5),
            .. Range("Cards from each deck", CardsFromEachDeck, 1, 50),
            .. Range("AI writing per day", AiPerDay, 0, 10000),
            .. Range("AI writing per visitor", AiPerVisitor, 0, 1000),
            .. Choice("Questions cards", QuestionsCards, 1, 100),
            .. Choice("Guess the answer cards", GuessCards, 1, 100),
            .. Choice("Never have I ever cards", NeverCards, 1, 100),
            .. Choice("Give it to… cards", HandoffCards, 1, 100),
            .. Choice("Me or you cards", MeYouCards, 1, 100),
            .. Choice("Odd question rounds", OddRounds, 1, 30),
            .. Choice("Same wavelength rounds", MatchRounds, 1, 30),
            .. Choice("Higher or lower traits", HigherTraits, 1, 10),
            .. Choice("How you see me turns", MirrorLaps, 1, 15),
            .. Choice("Life auction lots", AuctionLots, 1, 30),
            .. Choice("Closest wins cards", ClosestCards, 1, 40),
            .. Choice("Map quiz turns", MapTurns, 1, 20),
            .. Range("Map quiz: seconds to answer", Map.Seconds, 5, 120),
            .. Choice("Sabotage rounds", SabotageRounds, 1, 30),
            .. Range("Sabotage: seconds to answer", Sabotage.Seconds, 10, 120),
            .. Range("Sabotage: fog", Sabotage.FogMs, 500, 5000),
            .. Range("Sabotage: fog with half the time", Sabotage.FogHalfMs, 500, 5000),
            .. Enum.GetValues<Sabotage>().SelectMany(k => Range($"Sabotage: price of {k}", Sabotage.PriceOf(k), 0, 500)),
            .. Choice("Tunnels rooms", TunnelRooms, 3, 15),
            .. Range("Tunnels: seconds in a collapsing room", Tunnels.CollapseSeconds, 10, 120),
            .. Choice("Conquest rounds", ConquestRounds, 2, 30),
            .. Range("Conquest: seconds for orders", Conquest.Seconds, 20, 300),
            .. Range("Conquest: armies on a castle at the start", Conquest.StartArmies, 1, 20),
            .. Range("Conquest: new armies a round, at the least", Conquest.MinArmies, 1, 20),
            .. Range("Conquest: 1 star castle bonus", Conquest.Star1, 0, 300),
            .. Range("Conquest: 2 star castle bonus", Conquest.Star2, 0, 300),
            .. Range("Conquest: 3 star castle bonus", Conquest.Star3, 0, 300),
            .. Range("Conquest: general bonus", Conquest.General, 0, 300),
            .. Range("Conquest: price of a new general", Conquest.GeneralCost, 0, 50),
            .. Choice("Falling floor rounds", FloorRounds, 1, 10),
            .. Range("Falling floor: seconds for a step", Floor.Seconds, 3, 30),
            .. Choice("Glass bridge rounds", BridgeRounds, 1, 10),
            .. Range("Glass bridge: rows of the first bridge", Bridge.FirstRows, 4, BridgeGame.MaxRows),
            .. Range("Glass bridge: seconds the path is lit", Bridge.ShowSeconds, 1, 20),
            .. Range("Glass bridge: seconds for a step", Bridge.StepSeconds, 3, 30),
            .. Choice("Red light rounds", LightRounds, 1, 10),
            .. Range("Red light: steps to the finish", Light.Length, 10, 60),
            .. Range("Red light: time for a step", Light.StepMs, 300, 1500),
            .. Range("Red light: steps back when caught", Light.Back, 1, 20),
            .. Range("Red light: time to let go", Light.GraceMs, 200, 1500),
            .. Range("Red light: the longest race", Light.Seconds, 20, 180),
            .. Range("Red light: seconds to choose", Light.ChooseSeconds, 5, 60),
            .. Range("Red light: seconds to stand still", Light.StaySeconds, 1, 15),
            .. Choice("Three doors rounds", DoorsRounds, 1, 10),
            .. Range("Three doors: seconds to talk", Doors.TalkSeconds, 3, 60),
            .. Range("Three doors: seconds to choose", Doors.ChooseSeconds, 3, 30),
            .. Choice("Five in a row rounds", FiveRounds, 1, 10),
            .. Range("Five in a row: seconds for a move", Five.Seconds, 5, 180),
            .. Range("Five in a row: size of the board", Five.Size, 10, 30),
            .. Choice("Pieces rounds", PieceRounds, 1, 20),
            .. Range("Pieces: seconds per round", Pieces.Seconds, 20, 300),
            .. Range("Pieces: seconds when anyone can answer", Pieces.AnyoneSeconds, 0, Pieces.Seconds),
            .. Choice("Defuse bombs", DefuseBombs, 1, 10),
            .. Range("Defuse: seconds for the first bomb", Defuse.Seconds, 30, 900),
            .. Range("Defuse: seconds for every further puzzle", Defuse.MoreSeconds, 0, 300),
            .. Range("Defuse: the mistake that blows it up", Defuse.Mistakes, 1, 5),
            .. Range("Defuse: seconds for a group's first bomb", Defuse.GroupSeconds, 30, 900),
            .. Range("Defuse: most players on one bomb", Defuse.TeamMax, 3, 8),
            .. Choice("What do I have: boards", HaveBoards, 1, 10),
            .. Range("What do I have: things on a board", Have.Words, 8, 24),
            .. Range("What do I have: seconds per turn", Have.TurnSeconds, 15, 300),
            .. Range("What do I have: seconds to choose", Have.ChooseSeconds, 10, 120),
            .. Choice("Name something: questions", TopRounds, 1, 15),
            .. Range("Name something: seconds to read", Top.ReadSeconds, 0, 15),
            .. Range("Name something: seconds to press", Top.RaceSeconds, 10, 120),
            .. Range("Name something: seconds to answer", Top.AnswerSeconds, 10, 120),
            .. Range("Name something: seconds to steal", Top.StealSeconds, 10, 180),
            .. Range("Name something: points times, for a steal", Top.StealTimes, 1, 5),
            .. Range("Name something: mistakes", Top.Mistakes, 1, 5),
            .. Range("Name something: later questions", Top.LaterTimes, 1, 5),
            .. Range("Name something: last question", Top.LastTimes, 1, 5),
            .. Enumerable.Range(0, CardKinds.TopAnswers.Extras).SelectMany(i => Range($"Name something: points for answer {i + 1}", (Top.Points ?? new()).Of(i), 1, 100)),
            .. Range("Spy: rounds", Spy.Rounds, 1, 10),
            .. Range("Spy: players for two spies", Spy.BigGroup, 5, 20),
            .. Range("Spy: rounds with two spies", Spy.BigRounds, 1, 10),
            .. Range("Spy: seconds per question", Spy.QuestionSeconds, 10, 300),
            .. Range("Spy: seconds to vote", Spy.VoteSeconds, 10, 300),
            .. Range("Spy: seconds for the last guess", Spy.LastGuessSeconds, 10, 120),
            .. Range("Spy: first round with a twist", Spy.TwistFrom, 1, 10),
            .. Choice("Alias points to win", AliasTargets, 5, 200),
            .. Choice("Alias on your forehead: turns each", AliasTurns, 1, 10),
            .. Range("Alias: seconds per turn", Alias.Seconds, 15, 300),
            .. Range("Alias: points a skipped word costs", Alias.SkipCost, 0, 5),
            .. Choice("Mafia: seconds for a speech", MafiaSpeech, 10, 300),
            .. Range("Mafia: seconds for a tied player", Mafia.TieSeconds, 10, 300),
            .. Range("Mafia: seconds to vote", Mafia.VoteSeconds, 5, 120),
            .. Range("Mafia: seconds of the first night", Mafia.MeetSeconds, 10, 300),
            .. Range("Mafia: seconds of a night", Mafia.NightSeconds, 10, 300),
            .. Range("Mafia: players for two mafia", Mafia.TwoFrom, 7, 20),
            .. Range("Mafia: players for three mafia", Mafia.ThreeFrom, Math.Max(9, Mafia.TwoFrom + 1), 21),
            .. Range("Mafia: players for four mafia", Mafia.FourFrom, Math.Max(11, Mafia.ThreeFrom + 1), 22),
            .. Range("Our pick: cards dealt", PickDeal, 4, 40),
            .. Range("Our pick: cards kept", PickKeep, 2, PickDeal - 1),
        ];
    }
}

/// <summary>
/// The parts of the app that can be switched off and on again. Off only hides a part: what players earned stays and is
/// back when it is switched on. Everything is on unless the admin says otherwise.
/// </summary>
public sealed record Features
{
    /// <summary>XP, levels and what levels open; off, everything a level would open is open.</summary>
    public bool Levels { get; set; } = true;
    /// <summary>The question of the day and its gifts.</summary>
    public bool Daily { get; set; } = true;
    /// <summary>The weekly prize.</summary>
    public bool Prize { get; set; } = true;
    public bool Badges { get; set; } = true;
    /// <summary>Days in a row.</summary>
    public bool Streak { get; set; } = true;
    /// <summary>Decks players share with everyone.</summary>
    public bool SharedDecks { get; set; } = true;
    public bool Friends { get; set; } = true;
    /// <summary>The most XP and the most games this week, of everyone and of friends.</summary>
    public bool Leaders { get; set; } = true;
    /// <summary>Coins and the shop; off, the looks players put on stay on.</summary>
    public bool Coins { get; set; } = true;
    /// <summary>The shop shows its «coming soon» items; off, they are hidden.</summary>
    public bool ShopSoon { get; set; } = true;
    /// <summary>«Without hearing» in Alias: the guessers wear headphones with music and read the word off the lips.</summary>
    public bool Unheard { get; set; } = true;
    /// <summary>The history maps of «Նվաճում» (Greater Armenia, Tigran the Great, the Peloponnesian War); off, only the invented world.</summary>
    public bool ConquestMaps { get; set; } = true;
    /// <summary>«Փլվող հատակ» and «Ապակե կամուրջ»: the last one standing asks someone a question, answered out loud; off, only the game.</summary>
    public bool FloorQuestions { get; set; } = true;
    /// <summary>A host may add bots, in <see cref="BotRules.Games"/>; off, only the admin can, for testing.</summary>
    public bool Bots { get; set; } = true;
}
